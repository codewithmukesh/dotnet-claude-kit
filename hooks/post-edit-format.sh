#!/usr/bin/env bash
# Post-edit hook: format edited .cs files with dotnet format, or CSharpier when
# the repository uses it.
#
# By default this only queues the file (a few milliseconds) and stop-format.sh
# formats the whole queue once when Claude finishes its turn, one dotnet format
# call per project. Formatting after every edit cost several seconds per edit.
#
#   CWM_POST_EDIT_FORMAT=edit   format right after each edit (the old behaviour)
#   CWM_POST_EDIT_FORMAT=off    disable formatting. Claude Code cannot turn off
#                               a single plugin hook, so this is the way out.
#
# The file path comes from $1, CLAUDE_EDITED_FILE, or the PostToolUse stdin
# JSON ({"session_id":"...","tool_input":{"file_path":"..."}}).

set -euo pipefail

MODE="${CWM_POST_EDIT_FORMAT:-turn}"
[[ "$MODE" == "off" ]] && exit 0

# shellcheck source=hooks/format-lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/format-lib.sh"

FILE="${1:-${CLAUDE_EDITED_FILE:-}}"
SESSION=""
if [[ ! -t 0 ]]; then
    STDIN=$(cat)
    [[ -z "$FILE" ]] && FILE=$(json_field "$STDIN" '.tool_input.file_path' file_path)
    SESSION=$(json_field "$STDIN" '.session_id' session_id)
fi

FILE=$(normalize_cs_file "$FILE")
[[ -z "$FILE" ]] && exit 0

if [[ "$MODE" != "edit" ]]; then
    printf '%s\n' "$FILE" >> "$(queue_file "$SESSION")"
    exit 0
fi

if uses_csharpier "$FILE"; then
    format_with_csharpier "$FILE"
    exit 0
fi

PROJECT=$(find_project "$FILE")
if [[ -n "$PROJECT" ]]; then
    format_with_dotnet "$PROJECT" "$FILE"
else
    echo "No .csproj or .sln found for $FILE, skipping format"
fi
exit 0
