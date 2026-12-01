#!/usr/bin/env python3
"""Copy the kit's always-on rules into the runnable starter.

The starter ships its own .claude/rules/ so a project generated with
`dotnet new cwm-modular-slices` gets the same rules as the kit. This script
keeps that copy identical to .claude/rules/.

Usage:
    python3 .github/scripts/sync_starter.py           # write the copy
    python3 .github/scripts/sync_starter.py --check   # exit 1 if the copy has drifted (CI)
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / ".claude" / "rules"
TARGET = REPO / "starters" / "modular-slices" / ".claude" / "rules"


def expected() -> dict[str, bytes]:
    return {p.name: p.read_bytes() for p in sorted(SOURCE.glob("*.md"))}


def actual() -> dict[str, bytes]:
    if not TARGET.is_dir():
        return {}
    return {p.name: p.read_bytes() for p in sorted(TARGET.glob("*.md"))}


def drift(want: dict[str, bytes], have: dict[str, bytes]) -> list[str]:
    problems = []
    for name in sorted(want.keys() - have.keys()):
        problems.append(f"missing: {name}")
    for name in sorted(have.keys() - want.keys()):
        problems.append(f"extra: {name}")
    for name in sorted(want.keys() & have.keys()):
        if want[name] != have[name]:
            problems.append(f"changed: {name}")
    return problems


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--check", action="store_true", help="fail on drift instead of writing")
    args = parser.parse_args()

    want = expected()
    if not want:
        print(f"no rules found in {SOURCE}", file=sys.stderr)
        return 1

    problems = drift(want, actual())
    if args.check:
        if problems:
            print("starters/modular-slices/.claude/rules is out of date:", file=sys.stderr)
            for problem in problems:
                print(f"  {problem}", file=sys.stderr)
            print("Run: python3 .github/scripts/sync_starter.py", file=sys.stderr)
            return 1
        print(f"starter rules in sync ({len(want)} files)")
        return 0

    TARGET.mkdir(parents=True, exist_ok=True)
    for name in actual().keys() - want.keys():
        (TARGET / name).unlink()
    for name, content in want.items():
        (TARGET / name).write_bytes(content)
    print(f"synced {len(want)} rules into {TARGET.relative_to(REPO).as_posix()}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
