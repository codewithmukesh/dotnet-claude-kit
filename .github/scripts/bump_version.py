#!/usr/bin/env python3
"""Bump the single dotnet-agent-kit version everywhere and cut a CHANGELOG release.

Usage: bump_version.py <x.y.z> [--dry-run] [--date YYYY-MM-DD]

Updates:
  .claude-plugin/plugin.json        "version"
  .claude-plugin/marketplace.json   plugins[0].version
  .kimi-plugin/plugin.json          "version"
  mcp/CWM.RoslynNavigator/src/CWM.RoslynNavigator.csproj   <Version>
  starters/CodeWithMukesh.Templates.csproj                 <PackageVersion>
  .mcp.json, .kimi-plugin/plugin.json, opencode.json,
  mcp-configs/mcp-servers.json      CWM.RoslynNavigator@x.y.z (dnx pin)
  CHANGELOG.md                      inserts "## [x.y.z] — <date>" under
                                    "## [Unreleased]", moving the unreleased
                                    entries beneath it and leaving Unreleased empty

The kit and the CWM.RoslynNavigator MCP server share one version. Merging the
bumped csproj to main publishes the navigator to NuGet (publish-nuget.yml), so
run this only for a real release. --dry-run prints a unified diff and writes
nothing.
Edits are textual, so existing JSON formatting is preserved.
"""

from __future__ import annotations

import argparse
import datetime
import difflib
import json
import re
import sys

SEMVER = re.compile(r"^\d+\.\d+\.\d+$")


def read(path: str) -> str:
    with open(path, encoding="utf-8", newline="") as f:
        return f.read()


def bump_json(path: str, new: str, in_plugins: bool) -> str:
    text = read(path)
    data = json.loads(text)
    old = data["plugins"][0]["version"] if in_plugins else data["version"]
    start = text.index('"plugins"') if in_plugins else 0
    pattern = re.compile(r'("version"\s*:\s*")' + re.escape(old) + '"')
    match = pattern.search(text, start)
    if match is None:
        raise SystemExit(f"{path}: could not locate version {old}")
    out = text[: match.start()] + match.group(1) + new + '"' + text[match.end() :]
    got = json.loads(out)
    check = got["plugins"][0]["version"] if in_plugins else got["version"]
    if check != new:
        raise SystemExit(f"{path}: version edit did not take effect")
    return out


CSPROJ = "mcp/CWM.RoslynNavigator/src/CWM.RoslynNavigator.csproj"


def bump_csproj(new: str) -> str:
    text = read(CSPROJ)
    out, n = re.subn(r"<Version>\d+\.\d+\.\d+</Version>", f"<Version>{new}</Version>", text, count=1)
    if n != 1:
        raise SystemExit(f"{CSPROJ}: no <Version>x.y.z</Version> found")
    return out


STARTER_CSPROJ = "starters/CodeWithMukesh.Templates.csproj"


def bump_starter(new: str) -> str:
    text = read(STARTER_CSPROJ)
    out, n = re.subn(r"<PackageVersion>\d+\.\d+\.\d+</PackageVersion>", f"<PackageVersion>{new}</PackageVersion>", text, count=1)
    if n != 1:
        raise SystemExit(f"{STARTER_CSPROJ}: no <PackageVersion>x.y.z</PackageVersion> found")
    return out


PIN_FILES = [".mcp.json", ".kimi-plugin/plugin.json", "opencode.json", "mcp-configs/mcp-servers.json"]
PIN = re.compile(r"CWM\.RoslynNavigator@\d+\.\d+\.\d+")


def bump_pin(path: str, new: str, text: str | None = None) -> str:
    text = read(path) if text is None else text
    out, n = PIN.subn(f"CWM.RoslynNavigator@{new}", text)
    if n == 0:
        raise SystemExit(f"{path}: no CWM.RoslynNavigator@x.y.z pin found")
    return out


def bump_changelog(new: str, date: str) -> str:
    text = read("CHANGELOG.md")
    eol = "\r\n" if "\r\n" in text else "\n"
    match = re.search(r"^## \[Unreleased\][ \t]*\r?\n", text, re.MULTILINE)
    if match is None:
        raise SystemExit("CHANGELOG.md: no '## [Unreleased]' heading")
    if re.search(rf"^## \[{re.escape(new)}\]", text, re.MULTILINE):
        raise SystemExit(f"CHANGELOG.md: already has a [{new}] section")
    nxt = re.search(r"^## \[", text[match.end() :], re.MULTILINE)
    end = match.end() + nxt.start() if nxt else len(text)
    body = text[match.end() : end].strip("\r\n")
    if not body.strip():
        raise SystemExit("CHANGELOG.md: [Unreleased] is empty, nothing to release")
    heading = f"## [{new}] — {date}"
    block = (
        f"## [Unreleased]{eol}{eol}{heading}{eol}{eol}{body}{eol}{eol}"
    )
    return text[: match.start()] + block + text[end:]


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("version", help="new version, x.y.z")
    parser.add_argument("--dry-run", action="store_true", help="print the diff only")
    parser.add_argument("--date", help="release date (default: today)")
    args = parser.parse_args()

    if not SEMVER.match(args.version):
        print(f"error: '{args.version}' is not x.y.z", file=sys.stderr)
        return 2
    date = args.date or datetime.date.today().isoformat()

    kimi = bump_json(".kimi-plugin/plugin.json", args.version, False)
    changes = {
        ".claude-plugin/plugin.json": bump_json(
            ".claude-plugin/plugin.json", args.version, False
        ),
        ".claude-plugin/marketplace.json": bump_json(
            ".claude-plugin/marketplace.json", args.version, True
        ),
        CSPROJ: bump_csproj(args.version),
        STARTER_CSPROJ: bump_starter(args.version),
        **{
            f: bump_pin(f, args.version, kimi if f == ".kimi-plugin/plugin.json" else None)
            for f in PIN_FILES
        },
        "CHANGELOG.md": bump_changelog(args.version, date),
    }

    for path, new_text in changes.items():
        old_text = read(path)
        if args.dry_run:
            diff = difflib.unified_diff(
                old_text.splitlines(keepends=True),
                new_text.splitlines(keepends=True),
                f"a/{path}",
                f"b/{path}",
                n=1,
            )
            sys.stdout.write("".join(diff))
        else:
            with open(path, "w", encoding="utf-8", newline="") as f:
                f.write(new_text)
    print(
        f"\n{'dry run: would bump' if args.dry_run else 'bumped'} to {args.version} "
        f"({date}), kit and navigator together"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
