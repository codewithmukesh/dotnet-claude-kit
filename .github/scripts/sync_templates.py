#!/usr/bin/env python3
"""Keep the text the templates share in one place.

Each templates/*/CLAUDE.md marks shared blocks with
<!-- kit:<name> --> ... <!-- /kit:<name> -->. This script rewrites every marked
block from BLOCKS below, so a change (say, how the navigator is installed) is
made once instead of in seven files. /dotnet-init starts from these templates,
so a stale block reaches every project it sets up.

  python3 .github/scripts/sync_templates.py          rewrite the templates
  python3 .github/scripts/sync_templates.py --check  fail if any is out of date
"""
import glob
import re
import sys

BLOCKS = {
    "mcp-setup": (
        "> **Setup:** With the dotnet-agent-kit plugin installed there is nothing to "
        "set up: the plugin starts the server through `dotnet dnx` (.NET 10 SDK). "
        "Without the plugin, register it once with `claude mcp add --scope user "
        "cwm-roslyn-navigator -- dotnet dnx CWM.RoslynNavigator --yes`. "
        "Run `/doctor` if the tools are missing."
    ),
}

BLOCK_RE = re.compile(r"(<!-- kit:([\w-]+) -->\n)(.*?)(\n<!-- /kit:\2 -->)", re.DOTALL)


def sync(text: str, path: str, errors: list[str]) -> str:
    def replace(match: re.Match) -> str:
        name = match.group(2)
        if name not in BLOCKS:
            errors.append(f"{path}: unknown shared block '{name}'")
            return match.group(0)
        return match.group(1) + BLOCKS[name] + match.group(4)

    return BLOCK_RE.sub(replace, text)


def main() -> int:
    check = "--check" in sys.argv
    errors: list[str] = []
    stale: list[str] = []
    for path in sorted(glob.glob("templates/*/CLAUDE.md")):
        with open(path, encoding="utf-8", newline="") as f:
            text = f.read()
        for name in BLOCKS:
            if f"<!-- kit:{name} -->" not in text:
                errors.append(f"{path}: missing shared block <!-- kit:{name} -->")
        new = sync(text, path, errors)
        if new != text:
            stale.append(path)
            if not check:
                with open(path, "w", encoding="utf-8", newline="") as f:
                    f.write(new)
    for e in errors:
        print(f"ERROR: {e}")
    if check and stale:
        for p in stale:
            print(f"ERROR: {p} is out of date; run python3 .github/scripts/sync_templates.py")
        return 1
    if not check:
        for p in stale:
            print(f"wrote {p}")
    if not errors and not stale:
        print("templates are up to date")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
