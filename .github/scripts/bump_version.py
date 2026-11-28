#!/usr/bin/env python3
"""Bump the kit version across every manifest and cut a CHANGELOG release.

Usage: bump_version.py <x.y.z> [--dry-run] [--date YYYY-MM-DD]

Updates:
  .claude-plugin/plugin.json        "version"
  .claude-plugin/marketplace.json   plugins[0].version
  .kimi-plugin/plugin.json          "version"
  CHANGELOG.md                      inserts "## [x.y.z] — <date>" under
                                    "## [Unreleased]", moving the unreleased
                                    entries beneath it and leaving Unreleased empty

Does NOT touch the MCP server csproj: CWM.RoslynNavigator has its own release
flow (see CONTRIBUTING.md). --dry-run prints a unified diff and writes nothing.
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

    changes = {
        ".claude-plugin/plugin.json": bump_json(
            ".claude-plugin/plugin.json", args.version, False
        ),
        ".claude-plugin/marketplace.json": bump_json(
            ".claude-plugin/marketplace.json", args.version, True
        ),
        ".kimi-plugin/plugin.json": bump_json(
            ".kimi-plugin/plugin.json", args.version, False
        ),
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
        f"({date}); MCP csproj untouched"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
