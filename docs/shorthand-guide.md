# dotnet-agent-kit Quick Reference

A compact reference for all components: slash commands, skills, agents, rules, hooks, and MCP tools.

---

## Slash Commands

Workflow skills at `skills/<name>/SKILL.md` — each registers its `/name` automatically (Claude Code merged slash commands into skills).

| Command | Description | Related Skill / Agent |
|---------|-------------|----------------------|
| `/dotnet-init` | Project setup (existing or greenfield) — detects or scaffolds, then generates CLAUDE.md | architecture-advisor / -- |
| `/spec` | Questions until human + AI agree, then the implementation plan, persisted to `docs/specs/` | architecture-advisor / -- |
| `/scaffold` | Architecture-aware feature scaffolding (templates inline) | modular-slices / -- |
| `/build-fix` | Bounded build-fix and test-fix loops | -- / build-error-resolver |
| `/verify` | 7-phase verification pipeline. Modes: `health` (letter grades), `security` (OWASP, secrets, packages, auth, CORS), `architecture` (dependency direction, layer and module leaks) | -- / code-reviewer |
| `/tdd` | Guided test-driven development workflow | testing / -- |
| `/code-review` | MCP-powered, blast-radius-prioritized code review, including security and performance | -- / code-reviewer |
| `/migrate` | EF Core schema, .NET version, and NuGet migrations. `/migrate packages` reports outdated packages, CVEs, license traps | ef-core / -- |
| `/de-sloppify` | Systematic code cleanup pass | -- / refactor-cleaner |
| `/wrap-up` | Session handoff lifecycle (end-of-session + session start). `/wrap-up checkpoint` saves mid-session: commit + brief handoff note | instinct-system / -- |
| `/doctor` | Checks the kit itself: .NET 10 SDK, `dotnet dnx`, bash for the hooks, the navigator, CLAUDE.md and rules, leftover old-name installs | -- / -- |

Instinct operations (status, export, import) are modes of the `instinct-system` skill — say "show instincts", "export instincts", or "import instincts".

---

## Skills (37 total)

11 are the workflow skills listed under Slash Commands above; the remaining 26 are knowledge skills:

### Knowledge skills (26)

| Category | Skills |
|----------|--------|
| Architecture | architecture-advisor (references: single-project VSA, Clean Architecture, DDD, solution structure), modular-slices |
| API | minimal-api (includes API versioning), openapi (includes Scalar), authentication, error-handling |
| API security | resource-authorization (IDOR, owner filters), api-hardening (HSTS, forwarded headers, CORS, limits), rate-limiting |
| Data | ef-core, configuration |
| Infrastructure | docker (includes SDK container publishing), ci-cd, aspire, dependency-injection |
| Observability | logging (includes Serilog), opentelemetry |
| Resilience & Performance | caching, resilience (includes typed HTTP clients) |
| Messaging | messaging |
| Language | modern-csharp |
| Console & Desktop | console-cli, desktop-mvvm (WPF and Avalonia), native-aot |
| Testing | testing |
| Learning | instinct-system (confidence-scored instincts, convention detection, correction capture, discovery logging; status/export/import modes) |

For context discipline, parallel worktrees and subagent patterns, see `docs/claude-code-workflow.md`.

---

## Agents (3)

| Agent | Triggers | Primary Skills |
|-------|----------|---------------|
| code-reviewer | "review this code", "PR review", "security review", "performance review", "conventions" | code-review, instinct-system |
| build-error-resolver | Build failures, compilation errors | modern-csharp, build-fix |
| refactor-cleaner | "clean up", "dead code", "refactor", "remove unused" | modern-csharp, de-sloppify |

Everything else (architecture, APIs, EF Core, testing, DevOps, console and desktop) is handled by skills that load on demand.

---

## Rules (8)

| Rule File | Scope | Key Enforcement |
|-----------|-------|----------------|
| `coding-style.md` | All C# files | File-scoped namespaces, primary constructors, sealed, records, collection expressions |
| `architecture.md` | Solution structure | Modular slices default, one IEndpoint per feature, no repo over EF, dependency direction, contracts-only module boundaries |
| `security.md` | All code | No hardcoded secrets, parameterized queries, explicit auth, HTTPS, no PII in logs |
| `testing.md` | Test projects | Integration-first, Testcontainers, AAA, behavior over implementation, no InMemory DB |
| `performance.md` | All code | CancellationToken, TimeProvider, IHttpClientFactory, HybridCache, async all the way |
| `error-handling.md` | All code | TypedResults unions, ProblemDetails with stable codes, no broad catch, IExceptionHandler, boundary validation |
| `packages.md` | NuGet packages | Always latest stable, never hardcode from training data, `dotnet add` without --version |
| `workflow.md` | Agent and git workflow | MCP-first, subagent and model selection, conventional commits, never skip hooks or force-push main |

All rules have `alwaysApply: true` -- they are enforced on every interaction. Together they are 233 lines. `.cursor/rules/dotnet-rules.md` is generated from them by `.github/scripts/generate_cursor_rules.py`.

---

## Hooks & Automation Scripts (8)

Only the first four are Claude Code hooks (auto-run via `hooks/hooks.json`); the rest are git pre-commit hooks and workflow utilities (see `hooks/README.md`):

| Script | Kind | Behavior |
|-------------|-------|----------|
| `pre-bash-guard.sh` | Claude Code hook — PreToolUse (Bash) | Guards against dangerous bash commands |
| `post-edit-format.sh` | Claude Code hook — PostToolUse (Edit/Write) | Runs `dotnet format` on modified files, or CSharpier when the repo uses it |
| `post-scaffold-restore.sh` | Claude Code hook — PostToolUse (Edit/Write) | Runs `dotnet restore` after .csproj changes |
| `post-edit-slop-guard.sh` | Claude Code hook — PostToolUse (Edit/Write/MultiEdit) | Blocks added `#pragma warning disable` without a reason, skipped tests, `Assert.True(true)`, empty catches, `NotImplementedException` stubs |
| `pre-commit-format.sh` | Git pre-commit (manual install) | Verifies formatting before commit |
| `pre-commit-antipattern.sh` | Git pre-commit (manual install) | Scans for antipatterns before commit |
| `pre-build-validate.sh` | Utility script | Validates project structure before build |
| `post-test-analyze.sh` | Utility script (pipe test output) | Analyzes test results for insights |

---

## MCP Tools (24)

| Tool | Category | Purpose |
|------|----------|---------|
| `find_symbol` | Navigation | Locate type/method/property definitions |
| `find_references` | Navigation | Find all usages of a symbol |
| `find_implementations` | Navigation | Types implementing an interface or base class |
| `find_callers` | Navigation | Methods calling a specific method |
| `find_overrides` | Navigation | Overrides of virtual/abstract methods |
| `find_dead_code` | Analysis | Unused types, methods, properties |
| `get_symbol_detail` | Inspection | Full signature, parameters, XML docs, by name, SymbolId or file position |
| `get_public_api` | Inspection | Public members without reading the file |
| `get_type_hierarchy` | Inspection | Inheritance chain and derived types |
| `get_project_graph` | Structure | Solution dependency tree |
| `get_dependency_graph` | Structure | Recursive call graph for a method |
| `get_diagnostics` | Quality | Compiler errors and analyzer warnings |
| `get_test_coverage_map` | Quality | Heuristic test coverage by naming |
| `detect_antipatterns` | Quality | .NET anti-patterns via Roslyn |
| `detect_circular_dependencies` | Quality | Cycles in project or type deps |
| `get_symbol_source` | Navigation | Bounded source of one member |
| `get_file_outline` | Navigation | File skeleton without bodies |
| `get_nuget_packages` | Dependencies | Package inventory, CPM-aware |
| `get_endpoint_map` | API | Routes + auth posture per endpoint |
| `get_di_registrations` | Quality | DI lifetimes, duplicates, captive deps |
| `resolve_stack_trace` | Diagnostics | Maps exception frames to file:line in your code |
| `analyze_change_impact` | Analysis | Callers, implementers and tests affected by a change |
| `preview_rename` | Analysis | What a semantic rename would change, without writing |
| `get_workspace_status` | Structure | What is loaded, warm-up progress, load problems |

---

## Cross-Reference: Command to Skill to Agent

| Command | Primary Skill(s) | Primary Agent | Support Agent(s) |
|---------|-----------------|---------------|-------------------|
| `/dotnet-init` | architecture-advisor | -- | -- |
| `/spec` | architecture-advisor | -- | -- |
| `/scaffold` | modular-slices | -- | -- |
| `/build-fix` | -- | build-error-resolver | -- |
| `/verify` (`health`, `security`, `architecture` modes) | authentication, resource-authorization, api-hardening, rate-limiting, architecture-advisor | code-reviewer | -- |
| `/tdd` | testing | -- | -- |
| `/code-review` | -- | code-reviewer | -- |
| `/migrate` (`packages` mode) | ef-core | -- | -- |
| `/de-sloppify` | -- | refactor-cleaner | code-reviewer |
| `/wrap-up` (`checkpoint` mode) | instinct-system | -- | -- |
| `/doctor` | -- | -- | -- |
