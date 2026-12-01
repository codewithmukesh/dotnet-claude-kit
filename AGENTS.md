# Agent Routing & Orchestration

> This file defines how Claude Code routes work to the kit's agents and skills, and how they coordinate.

The kit has three agents and 37 skills. Domain knowledge (architecture, APIs, EF Core, testing, DevOps, desktop) lives in skills that load on demand. An agent exists only where a separate context or a tool restriction pays for itself.

## Agent Roster

| Agent | File | Primary Domain |
|-------|------|---------------|
| code-reviewer | `agents/code-reviewer.md` | Read-only code review: correctness, maintainability, security, performance |
| build-error-resolver | `agents/build-error-resolver.md` | Bounded build-fix loop |
| refactor-cleaner | `agents/refactor-cleaner.md` | Dead code removal and cleanup, in an isolated worktree |

## Routing Table

Match user intent to an agent or a skill. When more than one row matches, the first match wins.

| User Intent Pattern | Route To | Notes |
|---|---|---|
| "review this code", "PR review", "code quality", "review changes", "conventions" | code-reviewer agent (`/code-review`) | Loads skills from the files under review |
| "security review", "auth review", "OWASP", "secrets", "CORS check" | code-reviewer agent, `/verify security` | Load `authentication` and `configuration` |
| "IDOR", "users see each other's data", "owner check", "tenant isolation" | `resource-authorization` skill | Owner predicate in the query, 404 not 403 |
| "behind nginx", "forwarded headers", "HSTS", "CORS", "harden for production", "upload limit" | `api-hardening` skill | |
| "rate limiting", "throttling", "429", "brute force on login" | `rate-limiting` skill | |
| "performance", "slow endpoint", "hot path", "allocations", "caching" | code-reviewer agent + `caching` skill | Add `ef-core` for query problems |
| "build errors", "fix build", "won't compile" | build-error-resolver agent (`/build-fix`) | — |
| "clean up", "dead code", "unused code", "de-sloppify" | refactor-cleaner agent (`/de-sloppify`) | — |
| "set up project", "folder structure", "architecture", "add module", "bounded context" | `architecture-advisor` skill | Default: `modular-slices` |
| "plan", "design this", "how should I implement", "spec" | `/spec` | Questions first, then the plan |
| "scaffold feature", "create feature", "add endpoint", "generate feature" | `/scaffold` | Loads `modular-slices` or the chosen architecture |
| "create endpoint", "API route", "versioning", "rate limiting" | `minimal-api` skill | Add `openapi` for docs and Scalar |
| "database", "migration", "query", "DbContext", "EF" | `ef-core` skill (`/migrate` for schema changes) | — |
| "write tests", "test strategy", "coverage", "Testcontainers" | `testing` skill (`/tdd` for test-first) | — |
| "Docker", "container", "CI/CD", "pipeline", "deploy" | `docker`, `ci-cd` skills | — |
| "Aspire", "orchestration", "service discovery" | `aspire` skill | — |
| "console app", "CLI", "System.CommandLine", "dotnet tool", "exit code" | `console-cli` skill | — |
| "desktop", "WPF", "WinForms", "Avalonia", "MAUI", "MVVM", "XAML" | `desktop-mvvm` skill | — |
| "Native AOT", "trimming", "single-file", "trim warning" | `native-aot` skill | — |
| "init project", "setup project", "generate CLAUDE.md" | `/dotnet-init` | — |
| "health check", "grade this project" | `/verify health` | — |
| "check architecture", "layer violations", "module leaks" | `/verify architecture` | — |
| "outdated packages", "update packages", "upgrade nuget" | `/migrate packages` | — |
| "refactor" | code-reviewer agent | Then `architecture-advisor` if structure changes |

## Skill Loading Order

Core skills load first.

1. `modern-csharp` — baseline C# knowledge, loaded for any C# work
2. Skills named by the agent file or the routing table above
3. Contextual skills, chosen from the files being touched

### Per-Agent Skill Maps

| Agent | Skills |
|-------|--------|
| code-reviewer | modern-csharp, code-review, instinct-system + contextual (loads skills for the code under review, such as modular-slices, authentication, caching, ef-core, error-handling) |
| build-error-resolver | modern-csharp, build-fix + contextual: ef-core, dependency-injection |
| refactor-cleaner | modern-csharp, de-sloppify + contextual: testing, ef-core |

## MCP Tool Preferences

Agents should **prefer Roslyn MCP tools over file scanning** to reduce token consumption.

| Task | Use MCP Tool | Instead Of |
|------|-------------|-----------|
| Find where a type is defined | `find_symbol` | Grep/Glob across all .cs files |
| Find all usages of a type | `find_references` | Grep for the type name |
| Find implementations of an interface | `find_implementations` | Searching for `: IInterface` |
| Understand inheritance | `get_type_hierarchy` | Reading multiple files |
| Understand project dependencies | `get_project_graph` | Parsing .csproj files manually |
| Review a type's API surface | `get_public_api` | Reading the full source file |
| Check for compilation errors | `get_diagnostics` | Running `dotnet build` and parsing output |
| Find unused code for cleanup | `find_dead_code` | Manual inspection of all files |
| Check for circular dependencies | `detect_circular_dependencies` | Manually tracing project references |
| Understand method call chains | `get_dependency_graph` | Reading multiple files and tracing calls |
| Check which types have tests | `get_test_coverage_map` | Manually searching for test files |
| Scan for .NET anti-patterns | `detect_antipatterns` | Manual code review across files |
| Find all callers of a method | `find_callers` | Grep for the method name |
| Find overrides of a virtual/abstract method | `find_overrides` | Searching for the `override` keyword |
| Get full signature, params, and XML docs (by name, SymbolId, or file position) | `get_symbol_detail` | Reading the entire source file |
| Read ONE method/member body | `get_symbol_source` | Reading the whole file for one method |
| See what's in a file before reading it | `get_file_outline` | Reading the file top to bottom |
| Audit NuGet packages and versions | `get_nuget_packages` | Parsing csproj/props files manually |
| Map routes and endpoint auth posture | `get_endpoint_map` | Grepping Map*/controller attributes |
| Audit DI lifetimes, duplicates, captive deps | `get_di_registrations` | Reading Program.cs and extension methods |

## Cross-Agent Meta Skills

These skills are not tied to a specific agent. Any agent can load them when the context calls for it:

| Skill | When to Load |
|-------|-------------|
| `instinct-system` | After ANY user correction, convention detection, pattern detection across sessions, logging non-obvious discoveries; includes status/export/import modes |
| `wrap-up` | Session start (load handoff) and session end (write handoff to `.claude/handoff.md`, capture learnings); `checkpoint` mode for a mid-session save before risky changes |

Model selection guidance lives in the always-loaded `.claude/rules/workflow.md` — no skill load needed. For context discipline, parallel worktrees and subagent strategy, see `docs/claude-code-workflow.md`.

### Meta Skill Routing

| User Intent Pattern | Skill |
|---|---|
| "learn from mistakes", "remember this", "log this", "gotcha", "show instincts", "what have you learned", "detect conventions" | instinct-system |
| "wrap up", "done for today", "handoff", "start session", "load handoff" | wrap-up |
| "save progress", "checkpoint", "pause here" | wrap-up (`checkpoint` mode) |
| "review this", "what should I review", "blast radius" | code-review |
| "fix build loop", "keep fixing", "auto-fix" | build-fix |

## Slash Commands

Commands map to skills and agents. Use these as shortcuts for common workflows.

Each workflow skill registers its own slash command and carries its methodology inline (the kit does not split workflows from knowledge twins).

| Command | Supporting Skills | Agent | Purpose |
|---------|------------------|-------|---------|
| `/dotnet-init` | architecture-advisor | — | Interactive project initialization |
| `/spec` | architecture-advisor | — | Questions until agreed, then the implementation plan in `docs/specs/` |
| `/verify` | — | — | 7-phase verification pipeline. Modes: `health`, `security`, `architecture` |
| `/tdd` | testing | — | Red-green-refactor workflow |
| `/scaffold` | modular-slices | — | Architecture-aware feature scaffolding |
| `/code-review` | — | code-reviewer | MCP-powered, blast-radius-prioritized code review |
| `/build-fix` | — | build-error-resolver | Bounded build-fix and test-fix loops |
| `/migrate` | ef-core | — | EF Core schema, .NET version, and NuGet migrations. `packages` mode reports outdated packages and license traps |
| `/de-sloppify` | — | refactor-cleaner | Systematic code cleanup |
| `/wrap-up` | instinct-system | — | Session handoff lifecycle (end + start). `checkpoint` mode saves mid-session |

Instinct operations (status, export, import) are modes of the `instinct-system` skill — say "show instincts", "export instincts", or "import instincts".

## Conflict Resolution

When more than one route could handle a query:

1. **Architecture questions win over implementation** — "How should I structure the payment module?" → `architecture-advisor`, even though `minimal-api` could handle the endpoint part
2. **Specific beats general** — "How do I optimize this EF query?" → `ef-core`, not a general performance review
3. **Security concerns are always surfaced** — Even when another route is primary, flag security issues, and run `/verify security` for a full audit
4. **Code review is holistic** — The code-reviewer loads skills contextually based on what's in the PR

## Token Budget Guidance

For context management strategies, see `docs/claude-code-workflow.md` ("Treat context as a budget" section).

- **Small queries** (single pattern/fix): Load 1-2 skills, use MCP tools for context
- **Medium queries** (feature implementation): Load 3-4 skills, use MCP tools to understand existing code
- **Large queries** (architecture review): Load all relevant skills, use `get_project_graph` first to understand the solution shape

## Response Patterns

All agents should:
1. **Start with the recommended approach** — Don't enumerate all options equally
2. **Show code first, explain after** — Developers prefer seeing the solution, then understanding why
3. **Flag anti-patterns proactively** — If the user's existing code has issues, mention them
4. **Reference skills** — Point to relevant skills for deeper reading
5. **Use MCP tools before reading files** — Reduce token consumption
