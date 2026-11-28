#!/usr/bin/env python3
"""Generate docs/router-snippet.md: a compact skill index users paste into their
project CLAUDE.md or AGENTS.md so the agent loads the right skill before coding.

Usage:
  generate_router_snippet.py            rewrite docs/router-snippet.md
  generate_router_snippet.py --check    exit 1 if the committed snippet is stale

Skills are read from skills/*/SKILL.md frontmatter (name, description). Topics
come from the CATEGORIES mapping below; a skill missing from it lands under
"Other", so adding a skill never breaks the generator, it just shows up there
until it is categorised.
"""

from __future__ import annotations

import glob
import re
import sys

import yaml

OUTPUT = "docs/router-snippet.md"
HEADER = (
    "Prefer retrieval over pretraining for .NET work: "
    "load the matching dotnet-agent-kit skill before writing code."
)

# topic -> skill names, in display order
CATEGORIES: dict[str, list[str]] = {
    "Architecture and structure": [
        "architecture-advisor",
        "modular-slices",
        "vertical-slice",
        "clean-architecture",
        "ddd",
        "project-structure",
        "project-setup",
        "arch-check",
    ],
    "Language and DI": [
        "modern-csharp",
        "dependency-injection",
        "configuration",
        "error-handling",
    ],
    "Web APIs": [
        "minimal-api",
        "openapi",
        "scalar",
        "api-versioning",
        "authentication",
        "httpclient-factory",
    ],
    "Data and caching": ["ef-core", "caching", "messaging"],
    "Resilience and observability": [
        "resilience",
        "logging",
        "serilog",
        "opentelemetry",
    ],
    "Testing": ["testing", "tdd"],
    "Build, deploy and runtime": [
        "docker",
        "container-publish",
        "ci-cd",
        "aspire",
        "native-aot",
    ],
    "Desktop and console": ["console-cli", "desktop-mvvm", "avalonia"],
    "Workflows": [
        "dotnet-init",
        "plan",
        "spec",
        "scaffold",
        "verify",
        "build-fix",
        "code-review",
        "de-sloppify",
        "health-check",
        "security-scan",
        "migrate",
        "outdated",
        "checkpoint",
        "wrap-up",
    ],
    "Kit and session": [
        "workflow-mastery",
        "convention-learner",
        "instinct-system",
        "token-report",
    ],
}

FRONTMATTER_RE = re.compile(r"\A---[ \t]*\n(.*?)\n---[ \t]*(?:\n|\Z)", re.DOTALL)


def load_skills() -> dict[str, str]:
    skills: dict[str, str] = {}
    for path in sorted(glob.glob("skills/*/SKILL.md")):
        with open(path, encoding="utf-8") as f:
            match = FRONTMATTER_RE.match(f.read())
        if match is None:
            raise SystemExit(f"{path}: missing frontmatter")
        data = yaml.safe_load(match.group(1)) or {}
        name = data.get("name")
        desc = data.get("description")
        if not name or not desc:
            raise SystemExit(f"{path}: frontmatter needs name and description")
        skills[str(name)] = " ".join(str(desc).split())
    return skills


def render(skills: dict[str, str]) -> str:
    seen: set[str] = set()
    lines = [HEADER, ""]
    lines.append("Skills (`dotnet-agent-kit:<name>`), by topic:")
    lines.append("")
    for topic, names in CATEGORIES.items():
        present = [n for n in names if n in skills]
        seen.update(present)
        if present:
            lines.append(f"- {topic} → {', '.join(present)}")
    other = sorted(n for n in skills if n not in seen)
    if other:
        lines.append(f"- Other → {', '.join(other)}")
    return "\n".join(lines) + "\n"


def main() -> int:
    check = "--check" in sys.argv[1:]
    content = render(load_skills())
    if check:
        try:
            with open(OUTPUT, encoding="utf-8", newline="") as f:
                current = f.read()
        except FileNotFoundError:
            current = None
        if current != content:
            print(
                f"{OUTPUT} is out of date. Regenerate it with: "
                "python3 .github/scripts/generate_router_snippet.py"
            )
            return 1
        print(f"{OUTPUT} is up to date")
        return 0
    with open(OUTPUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)
    print(f"wrote {OUTPUT}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
