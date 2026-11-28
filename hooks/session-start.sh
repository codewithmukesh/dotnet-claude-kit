#!/usr/bin/env bash
# SessionStart hook: in a .NET repository, add the kit's skill index and hard
# rules to the session (hooks/session-context.json, generated from
# docs/router-snippet.md and .claude/rules/ by
# .github/scripts/generate_session_context.py).
#
# Plugins cannot ship always-loaded rules, and without a nudge Claude rarely
# loads a skill, so this is what makes the kit active by default. Outside a
# .NET repository it prints nothing and costs nothing.
#
# CWM_SESSION_CONTEXT=off disables it.

[[ "${CWM_SESSION_CONTEXT:-on}" == "off" ]] && exit 0

root="${CLAUDE_PROJECT_DIR:-$PWD}"
ctx="$(dirname "${BASH_SOURCE[0]}")/session-context.json"
[[ -f "$ctx" ]] || exit 0

# A .NET project: a solution or project file at most three levels down,
# skipping build output and dependency folders.
found=$(find "$root" -maxdepth 3 \
  \( -name node_modules -o -name bin -o -name obj -o -name .git \) -prune -o \
  -type f \( -name '*.csproj' -o -name '*.fsproj' -o -name '*.sln' -o -name '*.slnx' \) \
  -print -quit 2>/dev/null)

[[ -n "$found" ]] || exit 0
cat "$ctx"
exit 0
