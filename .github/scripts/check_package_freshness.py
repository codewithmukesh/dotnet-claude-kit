#!/usr/bin/env python3
"""Check that the NuGet packages the kit tells users to install are still sound.

Usage: check_package_freshness.py [--output report.md] [--cache-dir DIR]
                                  [--cache-ttl HOURS] [--no-cache] [--offline]

Finds every package id the content tells users to install:
  dotnet add package <Id> [--version V]
  <PackageReference Include="Id" [Version="V"]>
  <PackageVersion  Include="Id" [Version="V"]>
across skills/, .claude/rules/, templates/ and knowledge/ (Markdown only).
Lines marked BAD / DON'T are ignored (see content_blocks.py for the rule).

For each id, one NuGet registration request (plus a page fetch only when the
index does not inline the newest versions) reports: exists, deprecated (and the
suggested alternative), latest stable version, and explicitly pinned versions.

Errors (exit 1):
  - package id does not exist on nuget.org
  - package (latest stable) is deprecated
  - a pinned version is a major behind the latest stable
  - a Microsoft.* / System.* / EF Core provider package is pinned below 10
    while a 10+ release exists (the kit targets net10.0, so 10.x is correct
    even when 11.x exists, and that is not flagged)
  - MediatR >= 13, AutoMapper >= 15, MassTransit >= 9 or FluentAssertions >= 8
    is installed (unpinned = latest) with no licence note within 25 lines
Warnings (exit 0): pin ahead of nuget, no stable release, a failed lookup.

The Markdown report goes to stdout and to --output when given. Results are
cached on disk (default: system temp dir, 6 hours) so reruns are cheap.
"""

from __future__ import annotations

import argparse
import gzip
import json
import re
import sys
import tempfile
import time
import urllib.error
import urllib.request
from dataclasses import dataclass, field
from pathlib import Path

sys.dont_write_bytecode = True  # keep .github/scripts free of __pycache__
import content_blocks as cb  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
SCAN = [
    "skills/**/*.md",
    ".claude/rules/*.md",
    "templates/**/*.md",
    "knowledge/**/*.md",
]
REGISTRATION = "https://api.nuget.org/v3/registration5-gz-semver2/{id}/index.json"
USER_AGENT = "dotnet-agent-kit-freshness-check"
TARGET_MAJOR = 10  # content targets net10.0

# Package families that follow the .NET major, so 10.x is right while 11.x exists.
RUNTIME_TRACKED = ("microsoft.", "system.", "npgsql.entityframeworkcore", "pomelo.entityframeworkcore")

# id (lower-case) -> first commercial / dual-licensed major.
COMMERCIAL = {"mediatr": 13, "automapper": 15, "masstransit": 9, "fluentassertions": 8}
LICENCE_NOTE_RE = re.compile(r"licen[cs]e|commercial|xceed|lucky\s*penny|\bRPL\b|\bpaid\b|procurement", re.I)
LICENCE_WINDOW = 25

ID = r"[A-Za-z][A-Za-z0-9_]*(?:\.[A-Za-z0-9_-]+)*"
ADD_RE = re.compile(rf"dotnet add (?:\S+ )?package\s+(?P<id>{ID})(?P<rest>[^`\n]*)")
VERSION_ARG_RE = re.compile(r"--version\s+[\"']?(?P<v>[^\s\"'`]+)")
REF_RE = re.compile(rf"<Package(?:Reference|Version)\s+[^>]*?Include=\"(?P<id>{ID})\"(?P<rest>[^>]*)>")
VERSION_ATTR_RE = re.compile(r"Version=\"(?P<v>[^\"]+)\"")


@dataclass
class Mention:
    path: str
    line: int
    pinned: str | None  # explicit version text, None when unpinned


@dataclass
class Info:
    exists: bool = False
    latest: str | None = None
    deprecated: dict | None = None  # {"reasons": [...], "message": str, "alternative": str | None}
    frameworks: list[str] | None = None  # target frameworks of the latest stable's dependency groups
    error: str | None = None
    cached: bool = False


def major(version: str) -> int | None:
    m = re.match(r"^\[?\(?\s*(\d+)", version)
    return int(m.group(1)) if m else None


def vkey(version: str) -> tuple[int, ...]:
    core = version.split("+")[0].split("-")[0]
    nums = [int(x) for x in re.findall(r"\d+", core)[:4]]
    return tuple(nums + [0] * (4 - len(nums)))


def is_stable(version: str) -> bool:
    return "-" not in version


# --------------------------------------------------------------------------- content


def collect() -> dict[str, list[Mention]]:
    found: dict[str, list[Mention]] = {}
    canon: dict[str, str] = {}

    def add(pkg: str, path: str, line: int, rest: str, is_add: bool) -> None:
        pkg = pkg.rstrip(".-")
        if not pkg or pkg.lower() in ("x", "name", "id"):
            return
        m = (VERSION_ARG_RE if is_add else VERSION_ATTR_RE).search(rest)
        pinned = m.group("v") if m else None
        if pinned and not re.match(r"^[\[(]?\d", pinned):
            pinned = None  # placeholder such as <newest> or $(Var)
        key = canon.setdefault(pkg.lower(), pkg)
        found.setdefault(key, []).append(Mention(path, line, pinned))

    def scan(path: str, n: int, text: str) -> None:
        for m in ADD_RE.finditer(text):
            add(m.group("id"), path, n, m.group("rest"), True)
        for m in REF_RE.finditer(text):
            add(m.group("id"), path, n, m.group("rest"), False)

    for md in cb.markdown_files(ROOT, SCAN):
        rel = md.relative_to(ROOT).as_posix()
        for n, text in cb.prose_lines(md):
            scan(rel, n, text)
        for block in cb.iter_blocks(md, ROOT):
            for offset, (text, bad) in enumerate(zip(block.lines, block.bad)):
                if not bad:
                    scan(rel, block.start + offset, text)
    return found


# --------------------------------------------------------------------------- nuget


def http_json(url: str, retries: int = 3, timeout: int = 30) -> dict | None:
    """GET a (possibly gzip) JSON document. None on 404; raises after retries."""
    last: Exception | None = None
    for attempt in range(retries):
        try:
            req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT, "Accept-Encoding": "gzip"})
            with urllib.request.urlopen(req, timeout=timeout) as resp:
                data = resp.read()
            if data[:2] == b"\x1f\x8b":
                data = gzip.decompress(data)
            return json.loads(data)
        except urllib.error.HTTPError as e:
            if e.code == 404:
                return None
            last = e
            if e.code not in (429, 500, 502, 503, 504):
                break
        except (urllib.error.URLError, TimeoutError, OSError) as e:
            last = e
        time.sleep(2 * (attempt + 1))
    raise RuntimeError(str(last))


def lookup(pkg: str) -> Info:
    index = http_json(REGISTRATION.format(id=pkg.lower()))
    if index is None:
        return Info(exists=False)
    entries: list[dict] = []
    pages = sorted(index.get("items", []), key=lambda p: vkey(p.get("upper", "0")), reverse=True)
    for page in pages:  # newest page first; stop once a stable listed release is seen
        items = page.get("items")
        if items is None:
            time.sleep(0.2)
            items = (http_json(page["@id"]) or {}).get("items", [])
        entries += [i["catalogEntry"] for i in items if "catalogEntry" in i]
        if any(is_stable(e["version"]) and e.get("listed", True) for e in entries):
            break
    stable = [e for e in entries if is_stable(e["version"]) and e.get("listed", True)]
    if not stable:
        return Info(exists=True)
    top = max(stable, key=lambda e: vkey(e["version"]))
    dep = top.get("deprecation")
    deprecated = None
    if dep:
        alt = dep.get("alternatePackage") or {}
        deprecated = {
            "reasons": dep.get("reasons", []),
            "message": (dep.get("message") or "").strip(),
            "alternative": alt.get("id"),
        }
    frameworks = [g.get("targetFramework", "") for g in top.get("dependencyGroups", [])]
    return Info(exists=True, latest=top["version"], deprecated=deprecated, frameworks=frameworks or None)


def supports_target(frameworks: list[str] | None) -> bool:
    """True when a package with these dependency-group frameworks installs on net10.0."""
    if not frameworks:
        return True  # unknown or no groups: assume compatible
    for fw in frameworks:
        low = fw.lower()
        if not low or low == "any" or low.startswith(("netstandard", ".netstandard", "netcoreapp")):
            return True
        m = re.match(r"^(?:net|\.netcoreapp,version=v)(\d+)\.(\d+)", low)
        if m and 5 <= int(m.group(1)) <= TARGET_MAJOR:
            return True
    return False


def cached_lookup(pkg: str, cache: Path | None, ttl_s: float) -> Info:
    file = cache / f"{pkg.lower()}.json" if cache else None
    if file and file.exists() and time.time() - file.stat().st_mtime < ttl_s:
        try:
            info = Info(**json.loads(file.read_text(encoding="utf-8")))
            info.cached = True
            return info
        except (ValueError, TypeError):
            pass
    try:
        info = lookup(pkg)
    except RuntimeError as e:
        return Info(error=str(e))
    if file:
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_text(json.dumps({k: v for k, v in info.__dict__.items() if k != "cached"}), encoding="utf-8")
    return info


# --------------------------------------------------------------------------- checks


def tracked(pkg: str) -> bool:
    return pkg.lower().startswith(RUNTIME_TRACKED)


def has_licence_note(mention: Mention) -> bool:
    lines = (ROOT / mention.path).read_text(encoding="utf-8").splitlines()
    lo, hi = max(mention.line - 1 - LICENCE_WINDOW, 0), mention.line + LICENCE_WINDOW
    return any(LICENCE_NOTE_RE.search(x) for x in lines[lo:hi])


@dataclass
class Result:
    pkg: str
    info: Info
    mentions: list[Mention]
    errors: list[str] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)


def evaluate(pkg: str, info: Info, mentions: list[Mention]) -> Result:
    r = Result(pkg, info, mentions)

    def where(m: Mention) -> str:
        return f"{m.path}:{m.line}"

    if info.error:
        r.warnings.append(f"lookup failed: {info.error}")
        return r
    if not info.exists:
        r.errors.append("does not exist on nuget.org (typo, renamed or removed?): " + ", ".join(sorted({where(m) for m in mentions})))
        return r
    if info.deprecated:
        d = info.deprecated
        alt = f"; use `{d['alternative']}` instead" if d["alternative"] else ""
        r.errors.append(f"deprecated ({', '.join(d['reasons']) or 'no reason given'}){alt}")
    if info.latest is None:
        r.warnings.append("no stable release listed")
        return r
    latest_major = major(info.latest) or 0
    if not tracked(pkg) and not supports_target(info.frameworks):
        unpinned = [m for m in mentions if m.pinned is None]
        if unpinned:
            r.errors.append(
                f"latest stable {info.latest} targets only {', '.join(info.frameworks or [])}, so an unpinned install on net{TARGET_MAJOR}.0 fails; "
                "name the newest version that supports it, at "
                + ", ".join(f"{m.path}:{m.line}" for m in unpinned)
            )
    for m in mentions:
        if m.pinned:
            pm = major(m.pinned)
            if pm is None:
                continue
            if tracked(pkg) and latest_major >= TARGET_MAJOR:
                if pm < TARGET_MAJOR:
                    r.errors.append(f"{where(m)} pins {m.pinned}; net{TARGET_MAJOR}.0 content needs {TARGET_MAJOR}.x or newer")
            elif pm < latest_major:
                r.errors.append(f"{where(m)} pins {m.pinned}, a major behind latest stable {info.latest}")
            elif pm > latest_major:
                r.warnings.append(f"{where(m)} pins {m.pinned}, newer than latest stable {info.latest} on nuget.org (typo or prerelease only?)")
        threshold = COMMERCIAL.get(pkg.lower())
        if threshold and (m.pinned is None or (major(m.pinned) or 0) >= threshold) and not has_licence_note(m):
            r.errors.append(f"{where(m)} recommends {pkg} >= {threshold} (commercial or dual-licensed) with no licence note nearby")
    return r


# --------------------------------------------------------------------------- report


def report(results: list[Result], offline: bool) -> str:
    errors = [r for r in results if r.errors]
    warnings = [r for r in results if r.warnings and not r.errors]
    out = ["# Package freshness report", ""]
    out.append(f"{len(results)} packages checked: **{len(errors)} with errors**, {len(warnings)} with warnings." + (" (offline: cache only)" if offline else ""))
    out.append("")
    if errors:
        out += ["## Errors", ""]
        for r in errors:
            out.append(f"### `{r.pkg}`")
            out += [f"- {e}" for e in r.errors + r.warnings]
            out.append("")
    if warnings:
        out += ["## Warnings", ""]
        for r in warnings:
            out.append(f"- `{r.pkg}`: " + "; ".join(r.warnings))
        out.append("")
    out += ["## All packages", "", "| Package | Latest stable | Pinned in content | Status |", "| --- | --- | --- | --- |"]
    for r in results:
        pins = ", ".join(sorted({m.pinned for m in r.mentions if m.pinned})) or "-"
        status = "ERROR" if r.errors else "warn" if r.warnings else "ok"
        if not r.info.exists and not r.info.error:
            latest = "missing"
        else:
            latest = r.info.latest or "?"
        out.append(f"| `{r.pkg}` | {latest} | {pins} | {status} |")
    out.append("")
    return "\n".join(out)


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--output", help="also write the Markdown report to this file")
    ap.add_argument("--cache-dir", default=str(Path(tempfile.gettempdir()) / "dotnet-agent-kit-freshness"))
    ap.add_argument("--cache-ttl", type=float, default=6.0, help="cache lifetime in hours")
    ap.add_argument("--no-cache", action="store_true")
    ap.add_argument("--offline", action="store_true", help="use cached lookups only (no network)")
    args = ap.parse_args()

    found = collect()
    cache = None if args.no_cache else Path(args.cache_dir)
    results: list[Result] = []
    for pkg in sorted(found, key=str.lower):
        if args.offline:
            file = cache / f"{pkg.lower()}.json" if cache else None
            info = Info(**json.loads(file.read_text(encoding="utf-8"))) if file and file.exists() else Info(error="not in cache")
        else:
            info = cached_lookup(pkg, cache, args.cache_ttl * 3600)
            if not info.cached:
                time.sleep(0.15)  # politeness between live requests
        results.append(evaluate(pkg, info, found[pkg]))

    if results and all(r.info.error for r in results):
        results[0].errors.append("every NuGet lookup failed; the report cannot be trusted")
    text = report(results, args.offline)
    print(text)
    if args.output:
        Path(args.output).write_text(text, encoding="utf-8")
    return 1 if any(r.errors for r in results) else 0


if __name__ == "__main__":
    sys.exit(main())
