---
alwaysApply: true
description: >
  How to work in a .NET repo with this kit: Roslyn MCP before reading files,
  verify before done, conventional atomic commits, never bypass hooks or
  force-push main.
---

# Workflow Rules

- **Use the cwm-roslyn-navigator MCP tools before reading files** (`find_symbol`, `find_references`, `get_symbol_detail`, `get_project_graph`). A symbol lookup costs a fraction of a 500-line file.
- **Check `get_project_graph` before adding projects or project references.** Prevents cycles and modules reaching into each other.
- **Load the matching skill before starting a task; check AGENTS.md if unsure which.** Skills carry the patterns and anti-patterns.
- **Never call work done without proof:** `dotnet build` and `dotnet test` green, or `/verify`. Pipe test output through `hooks/post-test-analyze.sh` when available.
- **Conventional commits (`feat:`, `fix:`, `refactor:`, `test:`, `docs:`, `chore:`), one logical change per commit, tests in the same commit as the code.** The body explains why.
- **Never skip hooks (`--no-verify`) and never force-push main.** Fix what the hook reports; force-push rewrites shared history.
- **Accept post-edit formatter changes; never revert them.**
- **Model tiers in configs are aliases (`fable`, `opus`, `sonnet`, `haiku`), never pinned IDs.** Sonnet for routine edits and tests, Opus for design reviews, Fable for high-stakes architecture.
