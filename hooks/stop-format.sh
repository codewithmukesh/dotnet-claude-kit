#!/usr/bin/env bash
# Stop hook: format every .cs file queued by post-edit-format.sh during the
# turn, once, with one dotnet format (or CSharpier) call per project.
# Always exits 0 and prints only failures, so it never blocks Claude stopping.
#
#   CWM_POST_EDIT_FORMAT=off|edit   nothing to do here (off, or formatted per edit)

set -uo pipefail

MODE="${CWM_POST_EDIT_FORMAT:-turn}"
[[ "$MODE" == "off" || "$MODE" == "edit" ]] && exit 0

# shellcheck source=hooks/format-lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/format-lib.sh"

SESSION=""
if [[ ! -t 0 ]]; then
    STDIN=$(cat)
    SESSION=$(json_field "$STDIN" '.session_id' session_id)
fi

QUEUE=$(queue_file "$SESSION")
[[ -s "$QUEUE" ]] || exit 0

# Take the queue first, so edits made while formatting go to the next turn.
WORK="$QUEUE.$$"
mv "$QUEUE" "$WORK" 2>/dev/null || exit 0

# Group by tool and project: lines of "<kind><TAB><group><TAB><file>". Plain
# sort and read, because macOS still ships bash 3.2 (no associative arrays).
GROUPFILE="$WORK.groups"
sort -u "$WORK" | while IFS= read -r f; do
    f=$(normalize_cs_file "$f")
    [[ -z "$f" ]] && continue
    if uses_csharpier "$f"; then
        printf 'csharpier\t%s\t%s\n' "$(dirname "$f")" "$f"
    else
        project=$(find_project "$f")
        [[ -n "$project" ]] && printf 'dotnet\t%s\t%s\n' "$project" "$f"
    fi
done | sort > "$GROUPFILE"
rm -f "$WORK"

flush() {
    [[ ${#files[@]} -eq 0 ]] && return 0
    if [[ "$kind" == "csharpier" ]]; then
        format_with_csharpier "${files[@]}"
    else
        format_with_dotnet "$group" "${files[@]}"
    fi
}

kind=""; group=""; files=()
while IFS=$'\t' read -r k g f; do
    if [[ "$k" != "$kind" || "$g" != "$group" ]]; then
        flush
        kind="$k"; group="$g"; files=()
    fi
    files+=("$f")
done < "$GROUPFILE"
flush
rm -f "$GROUPFILE"
exit 0
