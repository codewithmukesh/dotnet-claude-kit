#!/usr/bin/env python3
"""Enforce the kit's size budgets and report the always-loaded cost.

Hard limits (exit 1):
  knowledge skill SKILL.md        > 400 lines
  workflow skill (has '## What')  > 200 lines
  rule file                       > 100 lines
  all rules together              > 600 lines
  skill/agent description         > 1024 characters
  skills/*/references/*.md        > 600 lines
Warnings (exit 0): description > 600 characters.

Descriptions are loaded into every session, so total description characters
is the always-loaded cost of the kit; the summary prints it.
"""

from __future__ import annotations

import glob
import re
import sys

import yaml

SKILL_MAX = 400
WORKFLOW_MAX = 200
RULE_MAX = 100
RULES_TOTAL_MAX = 600
DESC_MAX = 1024
DESC_WARN = 600
REFERENCE_MAX = 600

FRONTMATTER_RE = re.compile(r"\A---[ \t]*\n(.*?)\n---[ \t]*(?:\n|\Z)", re.DOTALL)
WHAT_RE = re.compile(r"^## What[ \t]*$", re.MULTILINE)


def read(path: str) -> str:
    with open(path, encoding="utf-8") as f:
        return f.read()


def line_count(text: str) -> int:
    return len(text.splitlines())


def description(text: str) -> str | None:
    match = FRONTMATTER_RE.match(text)
    if match is None:
        return None
    try:
        data = yaml.safe_load(match.group(1))
    except yaml.YAMLError:
        return None
    if isinstance(data, dict) and isinstance(data.get("description"), str):
        return " ".join(data["description"].split())
    return None


def slash_only(text: str) -> bool:
    """disable-model-invocation skills are typed by the user; their description
    is not loaded into the model's context, so it is not always-loaded cost."""
    match = FRONTMATTER_RE.match(text)
    if match is None:
        return False
    try:
        data = yaml.safe_load(match.group(1))
    except yaml.YAMLError:
        return False
    return isinstance(data, dict) and data.get("disable-model-invocation") is True


def main() -> int:
    errors: list[str] = []
    warnings: list[str] = []
    sized: list[tuple[int, str, str]] = []  # (lines, kind, path)
    desc_chars: list[tuple[int, str]] = []
    slash_paths: set[str] = set()

    for path in sorted(glob.glob("skills/*/SKILL.md")):
        text = read(path)
        lines = line_count(text)
        workflow = bool(WHAT_RE.search(text))
        kind = "workflow" if workflow else "knowledge"
        sized.append((lines, kind, path))
        limit = WORKFLOW_MAX if workflow else SKILL_MAX
        if lines > limit:
            errors.append(f"{path}: {lines} lines ({kind} skill max {limit})")
        desc = description(text)
        if desc is not None:
            desc_chars.append((len(desc), path))
            if slash_only(text):
                slash_paths.add(path)

    for path in sorted(glob.glob("agents/*.md")):
        desc = description(read(path))
        if desc is not None:
            desc_chars.append((len(desc), path))

    rules_total = 0
    for path in sorted(glob.glob(".claude/rules/*.md")):
        lines = line_count(read(path))
        rules_total += lines
        sized.append((lines, "rule", path))
        if lines > RULE_MAX:
            errors.append(f"{path}: {lines} lines (rule max {RULE_MAX})")
    if rules_total > RULES_TOTAL_MAX:
        errors.append(f"rules total {rules_total} lines (max {RULES_TOTAL_MAX})")

    for path in sorted(glob.glob("skills/*/references/*.md")):
        lines = line_count(read(path))
        sized.append((lines, "reference", path))
        if lines > REFERENCE_MAX:
            errors.append(f"{path}: {lines} lines (reference max {REFERENCE_MAX})")

    for chars, path in desc_chars:
        if chars > DESC_MAX:
            errors.append(f"{path}: description is {chars} chars (max {DESC_MAX})")
        elif chars > DESC_WARN:
            warnings.append(
                f"{path}: description is {chars} chars (warn above {DESC_WARN})"
            )

    print("largest files (lines):")
    for lines, kind, path in sorted(sized, reverse=True)[:10]:
        print(f"  {lines:>5}  {kind:<9}  {path}")
    print("\nlongest descriptions (chars):")
    for chars, path in sorted(desc_chars, reverse=True)[:10]:
        print(f"  {chars:>5}  {path}")
    loaded = [(c, p) for c, p in desc_chars if p not in slash_paths]
    total = sum(c for c, _ in loaded)
    print(
        f"\nalways-loaded cost: {total} description chars across {len(loaded)} "
        f"skills+agents (~{total // 4} tokens), plus {len(slash_paths)} slash-only "
        f"skill(s) not loaded; rules total {rules_total}/{RULES_TOTAL_MAX} lines"
    )

    for w in warnings:
        print(f"WARNING: {w}")
    for e in errors:
        print(f"ERROR: {e}")
    if errors:
        print(f"{len(errors)} budget error(s) found")
        return 1
    print("all size budgets respected")
    return 0


if __name__ == "__main__":
    sys.exit(main())
