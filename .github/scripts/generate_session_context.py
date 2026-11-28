#!/usr/bin/env python3
"""Generate hooks/session-context.json: the context the SessionStart hook adds
in .NET repositories.

Usage:
  generate_session_context.py            rewrite hooks/session-context.json
  generate_session_context.py --check    exit 1 if the committed file is stale

Claude Code plugins cannot ship always-loaded rules, and evals showed Claude
rarely loads a skill on its own. So hooks/session-start.sh adds this block at
session start, but only when the working directory holds a .NET project. It
holds three things: the instruction to load skills first, the topic -> skill
index from docs/router-snippet.md, and a digest of .claude/rules (the bold
lead sentence of every rule bullet). The full rules stay available through
/dotnet-init, which can copy them into the project.

The output is pre-encoded hook JSON so the hook only has to `cat` it.
"""

from __future__ import annotations

import glob
import json
import os
import re
import sys

OUTPUT = "hooks/session-context.json"
SNIPPET = "docs/router-snippet.md"
BULLET = re.compile(r"^- \*\*(.+?)\*\*")


def router_lines() -> list[str]:
    with open(SNIPPET, encoding="utf-8") as f:
        lines = [l.rstrip() for l in f.read().replace("\r\n", "\n").splitlines()]
    return [l for l in lines if l.startswith("- ")]


def rule_digest() -> list[str]:
    out: list[str] = []
    for path in sorted(glob.glob(".claude/rules/*.md")):
        name = os.path.splitext(os.path.basename(path))[0]
        leads: list[str] = []
        with open(path, encoding="utf-8") as f:
            for line in f:
                m = BULLET.match(line)
                if m:
                    lead = m.group(1).strip()
                    if lead.endswith(":"):
                        # "**Every error response is ProblemDetails with a code:** `x`..."
                        # keeps the first sentence of the explanation
                        rest = line[m.end():].strip()
                        lead = lead + " " + re.split(r"(?<=[.;])\s", rest, maxsplit=1)[0]
                    leads.append(lead.rstrip(".;") + ".")
        if leads:
            out.append(f"{name}: " + " ".join(leads))
    return out


def render() -> str:
    parts = [
        "dotnet-agent-kit is installed and this is a .NET repository.",
        "",
        "Prefer retrieval over pretraining for .NET work: before writing, reviewing or "
        "planning .NET code, load the matching dotnet-agent-kit skill with the Skill tool "
        "(for example dotnet-agent-kit:ef-core). The skills hold verified .NET 10 patterns "
        "that differ from older training data.",
        "",
        "Skills by topic:",
        *router_lines(),
        "",
        "Hard rules (full text: run /dotnet-init to copy them into .claude/rules/):",
        *[f"- {line}" for line in rule_digest()],
    ]
    context = "\n".join(parts)
    payload = {
        "hookSpecificOutput": {
            "hookEventName": "SessionStart",
            "additionalContext": context,
        }
    }
    return json.dumps(payload, ensure_ascii=False, indent=2) + "\n"


def main() -> int:
    content = render()
    if "--check" in sys.argv:
        current = ""
        if os.path.isfile(OUTPUT):
            with open(OUTPUT, encoding="utf-8") as f:
                current = f.read().replace("\r\n", "\n")
        if current != content:
            print(f"::error::{OUTPUT} is stale. Run: python3 .github/scripts/generate_session_context.py")
            return 1
        print(f"{OUTPUT} is up to date")
        return 0
    with open(OUTPUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    ctx = json.loads(content)["hookSpecificOutput"]["additionalContext"]
    print(f"wrote {OUTPUT} ({len(ctx)} chars, ~{len(ctx) // 4} tokens)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
