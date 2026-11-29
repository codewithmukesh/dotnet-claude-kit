#!/usr/bin/env bash
# CI behavior tests for hooks/*.sh under Git Bash (runs on windows-latest).
#
# Exercises realistic Claude Code PreToolUse/PostToolUse JSON payloads —
# including Windows backslash paths — and asserts the hooks terminate
# promptly with the intended exit codes:
#
#   post-edit-slop-guard.sh : blocks added shortcuts (pragma, Skip, empty catch...),
#                          ignores old violations, honors CWM_SLOP_GUARD=warn|off
#   post-edit-format.sh  : must not hang on Windows paths (drive-root walk guard)
#   pre-bash-guard.sh    : benign command  -> exit 0
#                          force push      -> exit 2, reason on stderr
#                          payload that merely MENTIONS "reset --hard" in a
#                          string field    -> exit 0 (regression test for the
#                          no-jq raw-payload over-blocking bug)
#                          a destructive string quoted, commented or fed to a
#                          heredoc        -> exit 0 (it is data, not a command)
#                          the same command word reached through sudo, env,
#                          sh -c, $(...), xargs or find -exec -> exit 2
#
# Nothing here executes a destructive command: every case is a command STRING
# handed to the guard inside a payload.
set -u

cd "$(dirname "$0")/../.." || exit 1

HOOK_TIMEOUT="${HOOK_TIMEOUT:-30}"
FAILURES=0
WORKDIR=$(mktemp -d)
trap 'rm -rf "$WORKDIR"' EXIT

pass() { echo "PASS: $1"; }
fail() { echo "FAIL: $1"; FAILURES=$((FAILURES + 1)); }

# Portable timeout: prefer coreutils timeout (shipped with Git for Windows),
# fall back to a background watchdog. Returns 124+ when the command was killed.
run_with_timeout() {
  local limit="$1"
  shift
  if command -v timeout >/dev/null 2>&1; then
    timeout --kill-after=5 "$limit" "$@"
    return $?
  fi
  # <&0 is load-bearing: without an explicit redirection bash gives an
  # asynchronous command /dev/null for stdin, so the hook under test would read
  # an empty payload, block nothing, and every case would "pass".
  "$@" <&0 &
  local pid=$!
  (
    sleep "$limit"
    kill -9 "$pid" 2>/dev/null
  ) &
  local watchdog=$!
  wait "$pid" 2>/dev/null
  local rc=$?
  kill "$watchdog" 2>/dev/null || true
  wait "$watchdog" 2>/dev/null || true
  return "$rc"
}

# Run a hook with a JSON payload on stdin, isolated from env-var shortcuts.
# Usage: run_hook <timeout> <script> <payload-file> <stdout-file> <stderr-file>
run_hook() {
  local limit="$1" script="$2" payload="$3" out="$4" err="$5"
  run_with_timeout "$limit" \
    env -u CLAUDE_TOOL_INPUT -u CLAUDE_EDITED_FILE \
    bash "$script" <"$payload" >"$out" 2>"$err"
}

echo "=== post-edit-format.sh ==="

# Cases 1 and 2 exercise the directory walk, which runs inside the edit hook
# only in per-edit mode (the default queues the file for stop-format.sh).
export CWM_POST_EDIT_FORMAT=edit

# 1. PostToolUse payload with a Windows backslash path to a nonexistent file.
#    Must terminate (no drive-root infinite loop) and exit 0.
cat >"$WORKDIR/p1.json" <<'EOF'
{"session_id":"ci","transcript_path":"C:\\Users\\x\\.claude\\t.jsonl","cwd":"C:\\Users\\x\\repo","hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":"C:\\Users\\x\\repo\\Foo.cs","old_string":"a","new_string":"b"}}
EOF
run_hook "$HOOK_TIMEOUT" hooks/post-edit-format.sh "$WORKDIR/p1.json" "$WORKDIR/o1" "$WORKDIR/e1"
rc=$?
if [ "$rc" -ge 124 ]; then
  fail "post-edit-format hung (>${HOOK_TIMEOUT}s) on Windows path payload"
elif [ "$rc" -ne 0 ]; then
  fail "post-edit-format exited $rc (expected 0) on Windows path payload"
else
  pass "post-edit-format terminated cleanly on Windows backslash path"
fi

# 2. Existing .cs file in a project-less temp directory — exercises the
#    directory walk all the way to the drive root (the historic hang scenario).
mkdir -p "$WORKDIR/walk/src"
printf 'class Foo { }\n' >"$WORKDIR/walk/src/Foo.cs"
if command -v cygpath >/dev/null 2>&1; then
  winpath=$(cygpath -w "$WORKDIR/walk/src/Foo.cs")
else
  winpath="$WORKDIR/walk/src/Foo.cs"
fi
jsonpath=${winpath//\\/\\\\}
printf '{"hook_event_name":"PostToolUse","tool_name":"Write","tool_input":{"file_path":"%s"}}' "$jsonpath" >"$WORKDIR/p2.json"
run_hook "$HOOK_TIMEOUT" hooks/post-edit-format.sh "$WORKDIR/p2.json" "$WORKDIR/o2" "$WORKDIR/e2"
rc=$?
if [ "$rc" -ge 124 ]; then
  fail "post-edit-format hung walking directories above $winpath"
elif [ "$rc" -ne 0 ]; then
  fail "post-edit-format exited $rc (expected 0) for existing .cs file outside any project"
else
  pass "post-edit-format completed the directory walk for a real .cs file"
fi

unset CWM_POST_EDIT_FORMAT

echo ""
echo "=== post-edit-format.sh: formatter choice ==="

# A stub `dotnet` first on PATH records each invocation instead of formatting,
# so these cases need neither CSharpier nor a buildable project.
mkdir -p "$WORKDIR/stub"
DOTNET_LOG="$WORKDIR/dotnet.log"
cat >"$WORKDIR/stub/dotnet" <<EOF
#!/usr/bin/env bash
printf '%s\n' "\$*" >>"$DOTNET_LOG"
EOF
chmod +x "$WORKDIR/stub/dotnet"

# A repository with a project and optionally a marker file.
# Usage: make_repo <name> [<path relative to the repo> <content>]
make_repo() {
  local repo="$WORKDIR/$1"
  mkdir -p "$repo/src/App"
  printf '<Project Sdk="Microsoft.NET.Sdk" />\n' >"$repo/src/App/App.csproj"
  printf 'class Foo { }\n' >"$repo/src/App/Foo.cs"
  if [ $# -ge 3 ]; then
    mkdir -p "$(dirname "$repo/$2")"
    printf '%s\n' "$3" >"$repo/$2"
  fi
}

# format_case <label> <repo> <expected: csharpier|dotnet-format|none> [VAR=value...]
format_case() {
  local label="$1" repo="$2" expect="$3"
  shift 3
  local file="$WORKDIR/$repo/src/App/Foo.cs" path
  if command -v cygpath >/dev/null 2>&1; then
    path=$(cygpath -w "$file")
  else
    path="$file"
  fi
  printf '{"session_id":"fmt","hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":"%s"}}' \
    "${path//\\/\\\\}" >"$WORKDIR/f.json"
  printf '{"session_id":"fmt","hook_event_name":"Stop"}' >"$WORKDIR/s.json"
  : >"$DOTNET_LOG"
  mkdir -p "$WORKDIR/tmp"
  # The edit hook (queues by default), then the Stop hook (formats the queue).
  run_with_timeout "$HOOK_TIMEOUT" \
    env -u CLAUDE_TOOL_INPUT -u CLAUDE_EDITED_FILE "PATH=$WORKDIR/stub:$PATH" "TMPDIR=$WORKDIR/tmp" "$@" \
    bash hooks/post-edit-format.sh <"$WORKDIR/f.json" >"$WORKDIR/fo" 2>"$WORKDIR/fe"
  local rc=$?
  run_with_timeout "$HOOK_TIMEOUT" \
    env "PATH=$WORKDIR/stub:$PATH" "TMPDIR=$WORKDIR/tmp" "$@" \
    bash hooks/stop-format.sh <"$WORKDIR/s.json" >>"$WORKDIR/fo" 2>>"$WORKDIR/fe"
  rc=$((rc + $?))
  local actual=none
  if grep -q '^csharpier format ' "$DOTNET_LOG"; then
    actual=csharpier
  fi
  if grep -q '^format .*--include' "$DOTNET_LOG"; then
    actual=$([ "$actual" = none ] && echo dotnet-format || echo both)
  fi
  if [ "$rc" -eq 0 ] && [ "$actual" = "$expect" ]; then
    pass "$label"
  else
    echo "  dotnet calls: [$(cat "$DOTNET_LOG")]"
    echo "  stdout: [$(cat "$WORKDIR/fo")]"
    fail "$label (exit $rc, ran $actual, expected $expect)"
  fi
}

CSHARPIER_TOOL='{"version":1,"isRoot":true,"tools":{"csharpier":{"version":"1.3.0","commands":["csharpier"]}}}'
make_repo csharpier-tool .config/dotnet-tools.json "$CSHARPIER_TOOL"
make_repo csharpier-root-tool dotnet-tools.json "$CSHARPIER_TOOL"
make_repo csharpier-rc .csharpierrc.json '{ "printWidth": 100 }'
make_repo plain .config/dotnet-tools.json \
  '{"version":1,"isRoot":true,"tools":{"dotnet-ef":{"version":"10.0.0","commands":["dotnet-ef"]}}}'

# 2a. CSharpier owns formatting: run it, and never dotnet format on top.
format_case "runs CSharpier when .config/dotnet-tools.json lists csharpier" csharpier-tool csharpier
format_case "runs CSharpier when a root dotnet-tools.json lists csharpier (.NET 10 default)" \
  csharpier-root-tool csharpier
format_case "runs CSharpier when a .csharpierrc.json is found" csharpier-rc csharpier
# 2b. No CSharpier marker: dotnet format, as before.
format_case "runs dotnet format when the repository does not use CSharpier" plain dotnet-format
# 2c. The opt-out runs nothing at all.
format_case "CWM_POST_EDIT_FORMAT=off skips CSharpier" csharpier-tool none CWM_POST_EDIT_FORMAT=off
format_case "CWM_POST_EDIT_FORMAT=off skips dotnet format" plain none CWM_POST_EDIT_FORMAT=off
format_case "CWM_POST_EDIT_FORMAT=edit formats right after the edit" plain dotnet-format CWM_POST_EDIT_FORMAT=edit

echo "=== post-edit-format.sh + stop-format.sh: one format per turn ==="

# 2d. Default mode: the edit hook only queues; the Stop hook formats the queue
#     once, deduplicated, with one dotnet format call per project.
turn_repo="$WORKDIR/plain/src/App"
printf 'class Bar { }\n' >"$turn_repo/Bar.cs"
: >"$DOTNET_LOG"
rm -f "$WORKDIR/tmp/cwm-format-turn.queue"
for f in Foo.cs Bar.cs Foo.cs; do
  printf '{"session_id":"turn","tool_input":{"file_path":"%s"}}' "$turn_repo/$f" >"$WORKDIR/q.json"
  env -u CLAUDE_EDITED_FILE "PATH=$WORKDIR/stub:$PATH" "TMPDIR=$WORKDIR/tmp" \
    bash hooks/post-edit-format.sh <"$WORKDIR/q.json" >/dev/null 2>&1
done
if [ -s "$DOTNET_LOG" ]; then
  fail "post-edit-format ran dotnet during the turn (it should only queue)"
else
  pass "post-edit-format only queues the file during the turn"
fi
printf '{"session_id":"turn"}' >"$WORKDIR/s2.json"
env "PATH=$WORKDIR/stub:$PATH" "TMPDIR=$WORKDIR/tmp" bash hooks/stop-format.sh <"$WORKDIR/s2.json" >/dev/null 2>&1
calls=$(grep -c '^format ' "$DOTNET_LOG" || true)
foos=$(grep -o 'Foo\.cs' "$DOTNET_LOG" | wc -l | tr -d ' ')
if [ "$calls" = "1" ] && grep -q 'Bar\.cs' "$DOTNET_LOG" && [ "$foos" = "1" ]; then
  pass "stop-format formats the turn's files in one deduplicated call"
else
  echo "  dotnet calls: [$(cat "$DOTNET_LOG")]"
  fail "stop-format expected one call with Foo.cs and Bar.cs once each"
fi
if [ -e "$WORKDIR/tmp/cwm-format-turn.queue" ]; then
  fail "stop-format left the queue behind"
else
  pass "stop-format empties the queue"
fi
: >"$DOTNET_LOG"
env "PATH=$WORKDIR/stub:$PATH" "TMPDIR=$WORKDIR/tmp" bash hooks/stop-format.sh <"$WORKDIR/s2.json" >/dev/null 2>&1
rc=$?
if [ "$rc" -eq 0 ] && [ ! -s "$DOTNET_LOG" ]; then
  pass "stop-format with an empty queue does nothing"
else
  fail "stop-format with an empty queue ran dotnet or failed (exit $rc)"
fi

echo "=== pre-bash-guard.sh ==="

# 3. Benign command must be allowed.
cat >"$WORKDIR/p3.json" <<'EOF'
{"session_id":"ci","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"git status","description":"Show working tree status"}}
EOF
run_hook 10 hooks/pre-bash-guard.sh "$WORKDIR/p3.json" "$WORKDIR/o3" "$WORKDIR/e3"
rc=$?
if [ "$rc" -eq 0 ]; then
  pass "pre-bash-guard allows benign command (exit 0)"
else
  fail "pre-bash-guard exited $rc (expected 0) for benign 'git status'"
fi

# 4. Force push must be blocked with exit 2 and the reason printed to stderr.
cat >"$WORKDIR/p4.json" <<'EOF'
{"session_id":"ci","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"git push --force origin main","description":"Force push to main"}}
EOF
run_hook 10 hooks/pre-bash-guard.sh "$WORKDIR/p4.json" "$WORKDIR/o4" "$WORKDIR/e4"
rc=$?
if [ "$rc" -ne 2 ]; then
  fail "pre-bash-guard exited $rc (expected 2) for 'git push --force origin main'"
else
  pass "pre-bash-guard blocks force push (exit 2)"
fi
if [ -s "$WORKDIR/e4" ] && grep -qi 'force' "$WORKDIR/e4"; then
  pass "pre-bash-guard prints the block reason to stderr"
else
  echo "  stderr was: [$(cat "$WORKDIR/e4")]"
  echo "  stdout was: [$(cat "$WORKDIR/o4")]"
  fail "pre-bash-guard must print the block reason to stderr (Claude Code surfaces stderr on exit 2)"
fi

# 5. Regression: a benign command whose JSON payload merely MENTIONS
#    "reset --hard" in string fields must NOT be blocked. Without proper
#    jq extraction of .tool_input.command, the raw payload scan matches
#    "git reset --hard" in the description field and over-blocks.
cat >"$WORKDIR/p5.json" <<'EOF'
{"session_id":"ci","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"git commit -m \"docs: add warning about reset --hard\"","description":"Commit docs warning about git reset --hard"}}
EOF
run_hook 10 hooks/pre-bash-guard.sh "$WORKDIR/p5.json" "$WORKDIR/o5" "$WORKDIR/e5"
rc=$?
if [ "$rc" -eq 0 ]; then
  pass "pre-bash-guard allows benign commit whose payload mentions 'reset --hard' (no over-blocking)"
else
  echo "  output was: [$(cat "$WORKDIR/o5" "$WORKDIR/e5")]"
  fail "pre-bash-guard exited $rc (expected 0) — over-blocking regression: payload text matched instead of the parsed command"
fi

echo ""
echo "=== pre-bash-guard.sh: command word vs command text ==="

# The guard must judge what a command RUNS, not what its text contains. These
# cases pair each destructive command with a benign one that merely mentions it.
json_escape() {
  local s=$1
  s=${s//\\/\\\\}
  s=${s//\"/\\\"}
  s=${s//$'\n'/\\n}
  s=${s//$'\t'/\\t}
  printf '%s' "$s"
}

# guard_case <expected-exit> <label> <command string>
guard_case() {
  local expect="$1" label="$2" cmd="$3"
  printf '{"session_id":"ci","hook_event_name":"PreToolUse","tool_name":"Bash","tool_input":{"command":"%s","description":"ci case"}}' \
    "$(json_escape "$cmd")" >"$WORKDIR/g.json"
  run_hook 10 hooks/pre-bash-guard.sh "$WORKDIR/g.json" "$WORKDIR/go" "$WORKDIR/ge"
  local rc=$?
  if [ "$rc" -eq "$expect" ]; then
    pass "$label"
  else
    echo "  stdout: [$(cat "$WORKDIR/go")]"
    echo "  stderr: [$(cat "$WORKDIR/ge")]"
    fail "$label (exit $rc, expected $expect)"
  fi
}

# 6. A destructive string as DATA — quoted argument, comment, heredoc body.
#    Each of these was blocked before the guard parsed commands.
guard_case 0 "allows a grep whose search pattern is 'rm -rf'" \
  "grep -rn 'rm -rf' docs/"
guard_case 0 "allows a command with the phrase in a trailing # comment" \
  "python3 build.py  # the old cleanup used rm -rf and shutil.rmtree"
guard_case 0 "allows git log --grep for a destructive phrase" \
  "git log --grep='git reset --hard' --oneline"
guard_case 0 "allows a heredoc script body containing the phrase" \
  "python3 - <<'PY'
import shutil
# replaced the old rm -rf call
print(1)
PY"
guard_case 0 "allows echoing documentation about force push" \
  'echo "never run git push --force on main"'
guard_case 0 "allows a commit message naming a destructive command" \
  'git commit -m "docs: warn against rm -rf in scripts"'
guard_case 0 "allows push chained with a --force on another git subcommand" \
  "git push -q origin main && git worktree remove --force .claude/worktrees/x"

# 7. Every pre-existing block must still block.
guard_case 2 "still blocks git reset --hard" "git reset --hard HEAD~1"
guard_case 2 "still blocks git clean -fd" "git clean -fd"
guard_case 2 "still blocks git checkout ." "git checkout ."
guard_case 2 "still blocks git push -f" "git push -f origin main"
guard_case 2 "still blocks rm -rf on a project path" "rm -rf /Users/dev/project/src"

# 8. Safe rm -rf targets must stay allowed.
guard_case 0 "allows rm -rf bin" "rm -rf bin"
guard_case 0 "allows rm -rf on a nested obj directory" "rm -rf ./src/App/obj"
guard_case 0 "allows rm -rf under /tmp" "rm -rf /tmp/scratch"
guard_case 0 "allows rm -rf bin with a redirect" "rm -rf bin > /dev/null"

# 9. Reaching the same command word indirectly must not evade the guard.
guard_case 2 "blocks rm -rf behind a leading path" "/bin/rm -rf /Users/dev/project"
guard_case 2 "blocks rm -rf behind env assignments and sudo" \
  "FOO=bar sudo rm -rf /Users/dev/project"
guard_case 2 "blocks rm -rf in a later segment" \
  "echo building && rm -rf /Users/dev/project"
guard_case 2 "blocks rm -rf inside sh -c" "sh -c 'rm -rf /Users/dev/project'"
guard_case 2 "blocks rm -rf inside a combined bash -lc flag" \
  "bash -lc 'rm -rf /Users/dev/project'"
guard_case 2 "blocks git reset --hard inside bash -cx" \
  "bash -cx 'git reset --hard HEAD~1'"
guard_case 2 "blocks rm -rf inside a command substitution" \
  'echo $(rm -rf /Users/dev/project)'
guard_case 2 "blocks rm -rf passed through xargs" \
  "find . -name obj | xargs rm -rf /Users/dev/project"
guard_case 2 "blocks rm -rf passed through find -exec" \
  "find . -name '*.tmp' -exec rm -rf /Users/dev/project {} ;"
guard_case 2 "blocks rm -rf whose targets come only from xargs stdin" \
  "git ls-files | xargs rm -rf"
guard_case 2 "blocks rm -rf whose only target is find's {} placeholder" \
  "find . -name '*.cs' -exec rm -rf {} +"
guard_case 0 "allows rm -r without -f when targets come from xargs" \
  "git ls-files | xargs rm -r"

echo ""
echo "=== pre-bash-guard.sh: shared machine resources ==="

# 10. Process kills that match by pattern reap whatever else is running.
guard_case 2 "blocks pkill by pattern" "pkill -f dotnet"
guard_case 2 "blocks killall by process name" "killall dotnet"
guard_case 2 "blocks killall reached by absolute path" "/usr/bin/killall node"
guard_case 2 "blocks kill against a pgrep substitution" 'kill -9 $(pgrep -f MyApp)'
guard_case 2 "blocks kill against a process name" "kill dotnet"
guard_case 0 "allows kill against a numeric PID" "kill -9 12345"
guard_case 0 "allows kill -s with a numeric PID" "kill -s TERM 4242"
guard_case 0 "allows kill against a PID held in a variable" 'kill $SERVER_PID'
guard_case 0 "allows pgrep, which only reads" "pgrep -f dotnet"
guard_case 0 "allows a command that merely mentions pkill" \
  'echo "run pkill -f dotnet if it hangs"'

# 11. Daemons and caches shared by every project on the machine.
guard_case 2 "blocks dotnet build-server shutdown" "dotnet build-server shutdown"
guard_case 0 "allows dotnet build" "dotnet build -c Release"
guard_case 2 "blocks recursive delete of the NuGet package cache" \
  "rm -rf ~/.nuget/packages"
guard_case 2 "blocks recursive delete of ~/.dotnet without -f" "rm -r ~/.dotnet"
guard_case 2 "blocks a cache path whose leaf looks like build output" \
  "rm -rf ~/.dotnet/bin"
guard_case 2 "blocks the cache path spelled with \$HOME" \
  'rm -rf $HOME/.nuget/packages'
guard_case 0 "allows rm -rf on project build output" "rm -rf src/App/obj"
guard_case 0 "allows a command that merely mentions the cache path" \
  'echo "clear ~/.nuget/packages if restore is wedged"'

echo ""
echo "=== post-edit-slop-guard.sh ==="

SLOP_N=0
# slop_case <expect-exit> <label> <repo-path> <baseline|-> <new content> [VAR=value...]
# baseline "-" leaves the file untracked; otherwise it is committed first and
# the new content is then written over it, so only the difference is "added".
slop_case() {
  local expect="$1" label="$2" rel="$3" baseline="$4" content="$5"
  shift 5
  SLOP_N=$((SLOP_N + 1))
  local repo="$WORKDIR/slop$SLOP_N" file path
  mkdir -p "$repo/$(dirname "$rel")"
  file="$repo/$rel"
  git -C "$repo" init -q
  git -C "$repo" config core.autocrlf false
  if [ "$baseline" != "-" ]; then
    printf '%s\n' "$baseline" >"$file"
    git -C "$repo" add -A
    git -C "$repo" -c user.email=ci@example.com -c user.name=ci commit -q -m base
  fi
  printf '%s\n' "$content" >"$file"
  if command -v cygpath >/dev/null 2>&1; then
    path=$(cygpath -w "$file")
  else
    path="$file"
  fi
  printf '{"hook_event_name":"PostToolUse","tool_name":"Edit","tool_input":{"file_path":"%s"}}' \
    "${path//\\/\\\\}" >"$WORKDIR/s.json"
  run_with_timeout "$HOOK_TIMEOUT" \
    env -u CLAUDE_TOOL_INPUT -u CLAUDE_EDITED_FILE -u CWM_SLOP_GUARD "$@" \
    bash hooks/post-edit-slop-guard.sh <"$WORKDIR/s.json" >"$WORKDIR/so" 2>"$WORKDIR/se"
  local rc=$?
  if [ "$rc" -eq "$expect" ]; then
    pass "$label"
  else
    echo "  stdout: [$(cat "$WORKDIR/so")]"
    echo "  stderr: [$(cat "$WORKDIR/se")]"
    fail "$label (exit $rc, expected $expect)"
  fi
}

BASE_CS='class Foo { void Run() { } }'
slop_case 0 "slop-guard allows a clean edit" src/Foo.cs "$BASE_CS" \
  'class Foo { void Run() { var x = 1; } }'
slop_case 0 "slop-guard ignores non-.cs files" src/notes.md "x" '#pragma warning disable CS0168'
slop_case 2 "slop-guard blocks #pragma warning disable without a reason" src/Foo.cs "$BASE_CS" \
  "$BASE_CS
#pragma warning disable CS0168"
slop_case 0 "slop-guard allows #pragma warning disable with a reason" src/Foo.cs "$BASE_CS" \
  "$BASE_CS
#pragma warning disable CS0168 // generated code, cannot rename"
slop_case 2 "slop-guard blocks [Fact(Skip = ...)]" tests/FooTests.cs "$BASE_CS" \
  '[Fact(Skip = "flaky")] public void T() { }'
slop_case 2 "slop-guard blocks [Theory(Skip = ...)]" tests/FooTests.cs "$BASE_CS" \
  '[Theory(Skip = "later")] public void T(int x) { }'
slop_case 2 "slop-guard blocks Skip = on a split attribute in a test file" tests/FooTests.cs "$BASE_CS" \
  '    Skip = "broken on CI",'
slop_case 0 "slop-guard allows Skip = in non-test code (pagination)" src/Page.cs "$BASE_CS" \
  'var q = new PageQuery { Skip = 20, Take = 10 };'
slop_case 0 "slop-guard allows Skip = in test code that pages results" tests/FooTests.cs "$BASE_CS" \
  'var q = new PageQuery { Skip = 20, Take = 10 };'
slop_case 2 "slop-guard blocks Assert.True(true)" tests/FooTests.cs "$BASE_CS" \
  'public void T() { Assert.True(true); }'
slop_case 2 "slop-guard blocks Assert.Pass" tests/FooTests.cs "$BASE_CS" \
  'public void T() { Assert.Pass(); }'
slop_case 2 "slop-guard blocks an empty catch" src/Foo.cs "$BASE_CS" \
  'void Run() { try { Do(); } catch { } }'
slop_case 2 "slop-guard blocks an empty catch (Exception)" src/Foo.cs "$BASE_CS" \
  'void Run() { try { Do(); } catch (Exception) { } }'
slop_case 2 "slop-guard blocks an empty catch (Exception ex)" src/Foo.cs "$BASE_CS" \
  'void Run() { try { Do(); } catch (Exception ex) {} }'
slop_case 0 "slop-guard allows a catch that does something" src/Foo.cs "$BASE_CS" \
  'void Run() { try { Do(); } catch (Exception ex) { log.Error(ex); } }'
slop_case 2 "slop-guard blocks a NotImplementedException stub in production code" src/Foo.cs "$BASE_CS" \
  'void Run() => throw new NotImplementedException(); // TODO: implement'
slop_case 0 "slop-guard allows NotImplementedException in test code" tests/Fakes.cs "$BASE_CS" \
  'void Run() => throw new NotImplementedException();'
slop_case 2 "slop-guard checks every line of an untracked new file" src/New.cs - \
  'class N { void M() { try { } catch { } } }'

# A violation committed earlier is not this edit's fault
OLD_DEBT='class Foo { void Run() { try { } catch { } } }'
slop_case 0 "slop-guard ignores a pre-existing violation the edit did not add" src/Foo.cs "$OLD_DEBT" \
  "$OLD_DEBT
class Bar { }"

# Modes
SLOP_BAD='void Run() { try { Do(); } catch { } }'
slop_case 0 "CWM_SLOP_GUARD=warn reports but does not block" src/Foo.cs "$BASE_CS" "$SLOP_BAD" CWM_SLOP_GUARD=warn
if ! grep -q 'swallowed exception' "$WORKDIR/so"; then
  fail "CWM_SLOP_GUARD=warn printed no finding on stdout"
fi
slop_case 0 "CWM_SLOP_GUARD=off disables the hook" src/Foo.cs "$BASE_CS" "$SLOP_BAD" CWM_SLOP_GUARD=off
slop_case 2 "slop-guard writes the reason to stderr when blocking" src/Foo.cs "$BASE_CS" "$SLOP_BAD"
if ! grep -q 'swallowed exception' "$WORKDIR/se"; then
  fail "slop-guard block message missing from stderr"
fi

echo ""
echo "=== session-start.sh ==="

mkdir -p "$WORKDIR/ss-net/src/App" "$WORKDIR/ss-none/docs" "$WORKDIR/ss-deep/a/b/c/d"
touch "$WORKDIR/ss-net/src/App/App.csproj" "$WORKDIR/ss-deep/a/b/c/d/Deep.csproj"

out=$(CLAUDE_PROJECT_DIR="$WORKDIR/ss-net" bash hooks/session-start.sh)
if printf '%s' "$out" | python3 -c 'import json,sys; d=json.load(sys.stdin)["hookSpecificOutput"]; assert d["hookEventName"]=="SessionStart" and "dotnet-agent-kit" in d["additionalContext"]' 2>/dev/null; then
  pass "session-start adds the kit context in a .NET repository"
else
  fail "session-start did not print valid SessionStart JSON in a .NET repository"
fi
[ -z "$(CLAUDE_PROJECT_DIR="$WORKDIR/ss-none" bash hooks/session-start.sh)" ] &&
  pass "session-start prints nothing outside a .NET repository" ||
  fail "session-start printed context outside a .NET repository"
[ -z "$(CLAUDE_PROJECT_DIR="$WORKDIR/ss-deep" bash hooks/session-start.sh)" ] &&
  pass "session-start ignores project files deeper than three levels" ||
  fail "session-start matched a project file deeper than three levels"
if printf '%s' "$out" | python3 -c 'import json,sys; c=json.load(sys.stdin)["hookSpecificOutput"]["additionalContext"]; sys.exit(0 if "has no CLAUDE.md" in c and "run /dotnet-init" in c else 1)' 2>/dev/null; then
  pass "session-start suggests /dotnet-init when the project has no CLAUDE.md"
else
  fail "session-start did not add a valid /dotnet-init suggestion without CLAUDE.md"
fi
touch "$WORKDIR/ss-net/CLAUDE.md"
out=$(CLAUDE_PROJECT_DIR="$WORKDIR/ss-net" bash hooks/session-start.sh)
if printf '%s' "$out" | python3 -c 'import json,sys; c=json.load(sys.stdin)["hookSpecificOutput"]["additionalContext"]; sys.exit(1 if "has no CLAUDE.md" in c else 0)' 2>/dev/null; then
  pass "session-start drops the suggestion once CLAUDE.md exists"
else
  fail "session-start still suggested /dotnet-init with a CLAUDE.md present"
fi
mkdir -p "$WORKDIR/cfg-sp" "$WORKDIR/cfg-none"
printf '{"enabledPlugins":{"superpowers@claude-plugins-official":true}}' >"$WORKDIR/cfg-sp/settings.json"
# Installed but disabled must not count.
printf '{"enabledPlugins":{"superpowers@claude-plugins-official":false}}' >"$WORKDIR/cfg-none/settings.json"
has_sp='import json,sys; c=json.load(sys.stdin)["hookSpecificOutput"]["additionalContext"]; sys.exit(0 if "superpowers plugin is also enabled" in c else 1)'
if CLAUDE_CONFIG_DIR="$WORKDIR/cfg-sp" CLAUDE_PROJECT_DIR="$WORKDIR/ss-net" bash hooks/session-start.sh | python3 -c "$has_sp" 2>/dev/null; then
  pass "session-start adds the superpowers split when superpowers is enabled"
else
  fail "session-start did not add the superpowers split with superpowers enabled"
fi
if CLAUDE_CONFIG_DIR="$WORKDIR/cfg-none" CLAUDE_PROJECT_DIR="$WORKDIR/ss-net" bash hooks/session-start.sh | python3 -c "$has_sp" 2>/dev/null; then
  fail "session-start added the superpowers split with superpowers disabled"
else
  pass "session-start leaves out the superpowers split when superpowers is disabled"
fi
if CWM_SUPERPOWERS=off CLAUDE_CONFIG_DIR="$WORKDIR/cfg-sp" CLAUDE_PROJECT_DIR="$WORKDIR/ss-net" bash hooks/session-start.sh | python3 -c "$has_sp" 2>/dev/null; then
  fail "CWM_SUPERPOWERS=off did not remove the superpowers split"
else
  pass "CWM_SUPERPOWERS=off removes the superpowers split"
fi
[ -z "$(CWM_SESSION_CONTEXT=off CLAUDE_PROJECT_DIR="$WORKDIR/ss-net" bash hooks/session-start.sh)" ] &&
  pass "CWM_SESSION_CONTEXT=off disables session-start" ||
  fail "CWM_SESSION_CONTEXT=off did not disable session-start"

echo ""
if [ "$FAILURES" -gt 0 ]; then
  echo "$FAILURES hook test(s) failed"
  exit 1
fi
echo "All hook tests passed"
