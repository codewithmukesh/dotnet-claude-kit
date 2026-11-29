#!/usr/bin/env bash
# Shared helpers for post-edit-format.sh and stop-format.sh. Sourced, not run.

# Read a JSON string field from a hook payload: json_field PAYLOAD JQ_PATH NAME.
# Prefers jq (handles escapes such as \\ in Windows paths); falls back to sed
# on the bare field NAME and collapses \\ to \.
json_field() {
    local payload="$1" path="$2" field="$3" value=""
    if command -v jq >/dev/null 2>&1; then
        value=$(printf '%s' "$payload" | jq -r "${path} // empty" 2>/dev/null) || true
    fi
    if [[ -z "$value" ]]; then
        value=$(printf '%s' "$payload" | sed -n "s/.*\"${field}\"[[:space:]]*:[[:space:]]*\"\([^\"]*\)\".*/\1/p" | head -1) || true
        value="${value//\\\\/\\}"
    fi
    printf '%s' "$value"
}

# Per-session queue of edited .cs files, outside the repository.
queue_file() {
    local session="${1:-default}"
    session="${session//[^A-Za-z0-9_-]/}"
    printf '%s/cwm-format-%s.queue' "${TMPDIR:-/tmp}" "${session:-default}"
}

# A repository that uses CSharpier gets CSharpier, never dotnet format: the two
# disagree on indentation in places, so running both makes each undo the other.
# Detected the way CSharpier resolves its own config and local tool, walking up
# from the file.
uses_csharpier() {
    local dir manifest parent
    dir=$(dirname "$1")
    while true; do
        if [[ -f "$dir/.csharpierrc" || -f "$dir/.csharpierrc.json" \
            || -f "$dir/.csharpierrc.yaml" || -f "$dir/.csharpierrc.yml" ]]; then
            return 0
        fi
        # .NET 10 writes new tool manifests to the root, older SDKs to .config/
        for manifest in "$dir/dotnet-tools.json" "$dir/.config/dotnet-tools.json"; do
            if [[ -f "$manifest" ]] && grep -qi '"csharpier"' "$manifest" 2>/dev/null; then
                return 0
            fi
        done
        [[ -e "$dir/.git" ]] && return 1
        # Fixed-point guard: on Windows drive roots dirname "C:" returns "C:"
        parent=$(dirname "$dir")
        if [[ "$parent" == "$dir" || "$dir" == "." ]]; then
            return 1
        fi
        dir="$parent"
    done
}

# Nearest .csproj, else .sln, walking up from the file and stopping at the
# repository root (.git). Prints nothing if none. Globs, not find: find stats
# every entry, which takes many seconds per directory in Git Bash on a large
# folder such as a busy %TEMP%.
find_project() {
    local dir parent f ext
    dir=$(dirname "$1")
    while [[ "$dir" != "/" && "$dir" != "." ]]; do
        for ext in csproj sln; do
            for f in "$dir"/*."$ext"; do
                if [[ -f "$f" ]]; then
                    printf '%s' "$f"
                    return 0
                fi
            done
        done
        [[ -e "$dir/.git" ]] && break
        parent=$(dirname "$dir")
        [[ "$parent" == "$dir" ]] && break
        dir="$parent"
    done
}

# Format files that share one project with a single dotnet format call.
# `--include` takes paths relative to the current directory (an absolute path
# matches nothing), and the project must be a native path on Windows. Either
# mistake formats nothing and still exits 0, so failures are reported, never
# hidden. Always returns 0: mid-edit files routinely fail to compile.
format_with_dotnet() {
    local project="$1"; shift
    local cwd includes=() f out
    cwd=$(pwd)
    if command -v cygpath >/dev/null 2>&1; then
        cwd=$(cygpath -m "$cwd" 2>/dev/null || echo "$cwd")
        project=$(cygpath -w "$project" 2>/dev/null || echo "$project")
    fi
    for f in "$@"; do
        # Git Bash paths (/c/...) to the C:/... form the cwd uses
        if command -v cygpath >/dev/null 2>&1; then
            f=$(cygpath -m "$f" 2>/dev/null || echo "$f")
        fi
        case "$f" in
            "$cwd"/*) includes+=("${f#"$cwd"/}") ;;
            *) includes+=("$f") ;;
        esac
    done
    if ! out=$(dotnet format "$project" --include "${includes[@]}" --no-restore 2>&1); then
        echo "format: dotnet format failed for ${includes[*]} (left unformatted)"
        echo "$out"
    fi
    return 0
}

format_with_csharpier() {
    local out
    # Run from the first file's directory so `dotnet csharpier` resolves the
    # repository's local tool manifest.
    if ! out=$(cd "$(dirname "$1")" && dotnet csharpier format "$@" 2>&1); then
        echo "format: dotnet csharpier format failed for $* (left unformatted)"
        echo "$out"
    fi
    return 0
}

# Normalize a path for the walk: C:\a\b -> C:/a/b. Prints nothing unless it is
# an existing .cs file.
normalize_cs_file() {
    local f="${1//\\//}"
    [[ "$f" == *.cs && -f "$f" ]] && printf '%s' "$f"
    return 0
}
