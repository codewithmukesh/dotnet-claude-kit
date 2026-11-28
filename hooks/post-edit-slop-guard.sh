#!/usr/bin/env bash
# Post-edit hook: block "make it pass" shortcuts in C# the agent just wrote.
# After Edit/Write/MultiEdit on a .cs file, inspects ONLY the lines this edit
# added (git diff against HEAD; every line of an untracked file) and flags:
#
#   - #pragma warning disable with no trailing justification comment
#   - skipped tests:  [Fact(Skip...  [Theory(Skip...  Skip = "..." (test files)
#   - vacuous assertions:  Assert.True(true)  Assert.Pass
#   - swallowed exceptions:  catch { }  catch (Exception) { }
#   - throw new NotImplementedException() stubs in non-test code
#
# A violation that was already in the file is not reported: only added lines
# count, so an unrelated edit next to old debt never blocks.
#
# Exit 2 blocks and sends stderr back to the model; exit 0 allows.
#
#   CWM_SLOP_GUARD=warn  print the findings, never block (exit 0)
#   CWM_SLOP_GUARD=off   disable the hook (exit 0)
#
# Claude Code cannot turn off a single plugin hook, hence the switch.
# Limits: single-line patterns only (a catch block split over three lines is
# not seen), and a file outside any git repository is skipped, since without
# a baseline there is no way to tell which lines are new.
#
# File path comes from $1, CLAUDE_EDITED_FILE, or the PostToolUse stdin JSON.

MODE="${CWM_SLOP_GUARD:-block}"
if [[ "$MODE" == "off" ]]; then
    exit 0
fi

FILE="${1:-${CLAUDE_EDITED_FILE:-}}"

if [[ -z "$FILE" ]] && [[ ! -t 0 ]]; then
    STDIN=$(cat)
    if command -v jq >/dev/null 2>&1; then
        FILE=$(printf '%s' "$STDIN" | jq -r '.tool_input.file_path // empty' 2>/dev/null) || true
    fi
    if [[ -z "$FILE" ]]; then
        FILE=$(printf '%s' "$STDIN" | sed -n 's/.*"file_path"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' | head -1) || true
        # sed sees raw JSON escapes: collapse \\ to \ so the path is usable
        FILE="${FILE//\\\\/\\}"
    fi
fi

[[ -z "$FILE" ]] && exit 0

# Windows backslash paths (C:\Users\... -> C:/Users/...)
FILE="${FILE//\\//}"

[[ "$FILE" != *.cs ]] && exit 0
[[ ! -f "$FILE" ]] && exit 0

DIR=$(dirname "$FILE")
BASE=$(basename "$FILE")

# Not in a repository: no baseline, nothing to compare against
git -C "$DIR" rev-parse --is-inside-work-tree >/dev/null 2>&1 || exit 0

# Added lines. Tracked file with a HEAD: the diff. Otherwise every line.
if git -C "$DIR" rev-parse --verify -q HEAD >/dev/null 2>&1 \
    && git -C "$DIR" ls-files --error-unmatch -- "$BASE" >/dev/null 2>&1; then
    ADDED=$(git -C "$DIR" diff --no-color --no-ext-diff --unified=0 HEAD -- "$BASE" 2>/dev/null \
        | grep -E '^\+' | grep -vE '^\+\+\+' | sed 's/^+//') || true
else
    ADDED=$(cat "$FILE")
fi
ADDED="${ADDED//$'\r'/}"

[[ -z "$ADDED" ]] && exit 0

# Test code: any path segment mentioning "test", judged from the path inside
# the repository so a parent directory called "tests" does not count
REL="$(git -C "$DIR" rev-parse --show-prefix 2>/dev/null)$BASE"
IS_TEST=0
shopt -s nocasematch
[[ "$REL" == *test* ]] && IS_TEST=1
shopt -u nocasematch

FINDINGS=""

# add_finding <label> <extended-regex>: report up to 3 added lines that match
add_finding() {
    local label="$1" pattern="$2" hits
    hits=$(printf '%s\n' "$ADDED" | grep -E -- "$pattern" | head -3 | sed 's/^[[:space:]]*//' | cut -c1-120) || true
    if [[ -n "$hits" ]]; then
        FINDINGS+="  - ${label}"$'\n'
        while IFS= read -r line; do
            FINDINGS+="      ${line}"$'\n'
        done <<<"$hits"
    fi
}

# #pragma warning disable is fine with a reason after it: `// reason`
PRAGMA=$(printf '%s\n' "$ADDED" \
    | grep -E '#pragma[[:space:]]+warning[[:space:]]+disable' \
    | grep -vE '//[[:space:]]*[^[:space:]/]' | head -3 | sed 's/^[[:space:]]*//') || true
if [[ -n "$PRAGMA" ]]; then
    FINDINGS+="  - #pragma warning disable without a justification comment (add '// why')"$'\n'
    while IFS= read -r line; do
        FINDINGS+="      ${line}"$'\n'
    done <<<"$PRAGMA"
fi

add_finding "skipped test (fix or delete it, do not skip it)" '\[(Fact|Theory)[[:space:]]*\([^]]*Skip'
if [[ "$IS_TEST" == 1 ]]; then
    # xUnit's Skip always takes a string reason; requiring the quote keeps
    # paging code such as `new PageRequest { Skip = 20 }` out of it.
    add_finding "skipped test via Skip = (fix or delete it)" '\bSkip[[:space:]]*=[[:space:]]*"'
fi
add_finding "vacuous assertion (assert the behavior under test)" 'Assert\.True\([[:space:]]*true[[:space:]]*\)|Assert\.Pass\b'
add_finding "swallowed exception (handle it, log it, or let it propagate)" \
    'catch[[:space:]]*(\([[:space:]]*(System\.)?Exception([[:space:]]+[A-Za-z_][A-Za-z0-9_]*)?[[:space:]]*\))?[[:space:]]*\{[[:space:]]*\}'
if [[ "$IS_TEST" == 0 ]]; then
    add_finding "NotImplementedException stub in non-test code (implement it)" 'throw[[:space:]]+new[[:space:]]+NotImplementedException'
fi

[[ -z "$FINDINGS" ]] && exit 0

MSG="post-edit-slop-guard: $BASE adds shortcuts that make a build or test pass without fixing anything:
${FINDINGS}Fix the underlying problem instead. If one is deliberate, say why in a comment next to it.
(CWM_SLOP_GUARD=warn reports without blocking; CWM_SLOP_GUARD=off disables this hook.)"

if [[ "$MODE" == "warn" ]]; then
    printf '%s\n' "$MSG"
    exit 0
fi

printf '%s\n' "$MSG" >&2
exit 2
