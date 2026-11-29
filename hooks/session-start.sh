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

# Notes appended to the end of the additionalContext string, which the
# generator writes on a single line ending in a quote. JSON escapes only.
notes=''

# No CLAUDE.md yet: ask Claude to suggest /dotnet-init once.
if [[ ! -f "$root/CLAUDE.md" && ! -f "$root/.claude/CLAUDE.md" ]]; then
  notes+='\n\nThis project has no CLAUDE.md. Once, at a natural pause (not mid-task), suggest the user run /dotnet-init: it generates a CLAUDE.md for their stack and copies the kit rules into .claude/rules/. It is slash-only, so they type it themselves.'
fi

# Superpowers enabled: split the work so the two plugins never run the same
# process twice. Superpowers owns how to work; the kit owns .NET specifics.
# CWM_SUPERPOWERS=off skips this, CWM_SUPERPOWERS=on forces it.
# Enabled, not merely installed: enabledPlugins in user or project settings.
sp_enabled() {
  local f
  for f in "${CLAUDE_CONFIG_DIR:-$HOME/.claude}/settings.json" \
           "$root/.claude/settings.json" "$root/.claude/settings.local.json"; do
    grep -qsE '"superpowers@[^"]*"[[:space:]]*:[[:space:]]*true' "$f" && return 0
  done
  return 1
}
sp="${CWM_SUPERPOWERS:-auto}"
if [[ "$sp" == "on" ]] || { [[ "$sp" == "auto" ]] && sp_enabled; }; then
  notes+='\n\nThe superpowers plugin is also enabled. Split the work so no process runs twice: superpowers owns how to work (brainstorming, writing-plans, executing-plans, test-driven-development, systematic-debugging, requesting-code-review, verification-before-completion). dotnet-agent-kit owns .NET knowledge: load its knowledge skills (ef-core, testing, minimal-api and the rest) for what the code should look like, inside whatever superpowers process is running. Do not load dotnet-agent-kit:spec when brainstorming or writing-plans covers the task, or dotnet-agent-kit:tdd for the loop itself (load dotnet-agent-kit:testing for the xUnit v3 and Testcontainers patterns instead). dotnet-agent-kit:code-review adds the .NET checks to a superpowers review rather than replacing it. The kit commands /verify, /migrate, /scaffold, /build-fix, /de-sloppify and /doctor have no superpowers equivalent; use them as usual, and /verify is the .NET command set that verification-before-completion asks for.'
fi

if [[ -n "$notes" ]]; then
  # ENVIRON, not -v: awk would turn the \n escapes into raw newlines.
  CWM_NOTE="$notes" awk '/"additionalContext":/ { sub(/"$/, ENVIRON["CWM_NOTE"] "\"") } { print }' "$ctx"
  exit 0
fi
cat "$ctx"
exit 0
