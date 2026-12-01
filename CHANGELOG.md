# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.15.0] — 2026-12-01

Checked against .NET 10.0.15 (SDK 10.0.404), .NET 11.0.0 (SDK 11.0.100), C# 15, Aspire 17.0.0, EF Core 10.0.15, xUnit v3 4.0.x, Testcontainers 4.17 and Scalar.AspNetCore 3.4.

### Added
- **Three security skills.**
  - `resource-authorization` stops users reaching each other's data (IDOR). It covers owner-scoped by-id queries, 404 instead of 403 for another user's row, `AuthorizationHandler<TRequirement, TResource>` for shared access, EF Core 10 named owner/tenant filters, and a test where user A reads user B's order.
  - `api-hardening` covers HSTS and forwarded headers behind a proxy with `KnownIPNetworks`. The old `KnownNetworks` is obsolete in .NET 10 (ASPDEPR005), but the Microsoft proxy docs page still shows it. The skill also covers strict CORS, request body and upload limits, security headers, and no detailed errors in production.
  - `rate-limiting` uses the built-in middleware with per-user and per-IP partitions and a strict login policy. Rejections return 429 with `Retry-After`, and it explains that limits multiply with the number of instances behind a load balancer.
  - Every API was checked against the .NET 10 docs on Microsoft Learn. Per-endpoint `RequestSizeLimit` on minimal APIs and the `IFormFile` antiforgery requirement were also confirmed against Kestrel on .NET 10. The skills' C# blocks are compiled by the sample harness.
- **A runnable starter** at `starters/modular-slices`, installed with `dotnet new install ./starters/modular-slices` and `dotnet new cwm-modular-slices`. It is the solution the `modular-slices` references describe, built and tested:
  - .NET 10 with a `.slnx` solution, central package management and warnings as errors.
  - Two modules, Catalog and Orders, which talk through public contracts and a per-module outbox.
  - Minimal APIs with `TypedResults` + ProblemDetails, EF Core 10 on PostgreSQL, and built-in OpenAPI + Scalar.
  - Owner-scoped orders, rate limiting and forwarded headers.
  - xUnit v3 + Testcontainers integration tests and architecture tests, 35 tests in all.
  - An Aspire 17 AppHost, a Dockerfile, GitHub Actions CI, a `CLAUDE.md`, and the 8 rules in `.claude/rules/`. `.github/scripts/sync_starter.py` keeps those rules in step with the kit's.
  - `.github/workflows/starter.yml` installs the template, generates `Acme.Shop`, builds it with warnings as errors and runs every test. It also packs a template package, but never publishes it. The starter is free.
- **Rebus** in the messaging skill and package recommendations, as the MIT-licensed service bus next to MassTransit, which needs a commercial licence from v9.
- **Three eval cases** for the security skills, with deterministic regex graders and two strict rubrics. The suite now has 26 cases.
  - In the 2026-12-01 full run on Sonnet (2 runs per arm, $6.81), resource-authorization went from 0.33 to 1.0 and rate-limiting from 0.40 to 1.0.
  - api-hardening scored 1.0 with and without the plugin, because current Sonnet already knows `KnownIPNetworks` and HSTS. It stays as a regression check.
  - Overall the suite scores 0.99 with the plugin against 0.62 without (quality cases alone: 0.99 against 0.79).
- **CI guards.** The docs count check now also reads "Skills (N)" headings, knowledge-skill and workflow counts, `AGENTS.md` and `docs/reference.md`. A new step fails if Wolverine is named anywhere outside the one "not recommended" line.
- **Works alongside superpowers.** When the superpowers plugin is enabled in user or project settings, the session hook adds a short rule: superpowers owns process (brainstorming, plans, the TDD loop, debugging, review requests), and the kit owns .NET knowledge and its own commands. In headless side-by-side sessions without the rule, a planning request loaded both superpowers' brainstorming and the kit's `spec` in 1 of 3 runs; with the rule, no session loaded both. `CWM_SUPERPOWERS=off` disables it.
- **`/doctor`** checks the kit itself and prints one table with fixes: the .NET 10 SDK, `dotnet dnx`, bash for the hooks (Git for Windows), whether the navigator loaded the solution, CLAUDE.md and rules, leftover `dotnet-claude-kit` installs (which stop updating and double every hook), and which `CWM_*` switches are set. Read-only. Run it after installing or before filing a bug.
- **Routing evals on pull requests** (`.github/workflows/evals-pr.yml`). Any PR touching skills, agents, hooks, rules or evals runs the 8 routing cases once each without a baseline (about $0.70), and fails when a workflow skill stops loading for its usual request. Skips with a notice when there is no `ANTHROPIC_API_KEY` secret, which includes fork PRs.
- **The session hook suggests `/dotnet-init` once** when a .NET project has no CLAUDE.md.
- **Shared template text lives in one place.** Blocks marked `<!-- kit:<name> -->` in `templates/*/CLAUDE.md` come from `.github/scripts/sync_templates.py`; CI fails when a template drifts. `/dotnet-init` starts from these templates, so a stale block used to reach every project it set up.
- **Skill evals** (`evals/`). 23 cases run with `claude plugin eval`, each answered with and without the plugin: 15 quality cases (TypedResults unions, xUnit v3 + Testcontainers, EF Core packages pinned to 10.x, `UseOtlpExporter`, HybridCache, `IHttpClientFactory`, `TimeProvider`, built-in OpenAPI + Scalar, EF Core 10 named filters, pushing back on a repository over EF Core, the MediatR licence, modular slices, Native AOT, CommunityToolkit.Mvvm) and 8 routing cases, including one that checks no kit skill fires for a Python request. Graders are mostly free, deterministic regexes. `.github/workflows/evals.yml` runs the suite on demand (needs an `ANTHROPIC_API_KEY` secret). Results are in the README's "Does it work?" section.
- **SessionStart hook** (`hooks/session-start.sh`). In a .NET repo (a `.csproj`, `.fsproj`, `.sln` or `.slnx` within three levels) it adds a skill index and a digest of the 8 rules, about 1.5k tokens; outside .NET repos it adds nothing. Plugins can't ship always-on rules, and in the evals Claude loaded a kit skill in about 2 of 36 runs without it, against nearly every run with it. `CWM_SESSION_CONTEXT=off` disables it. The context is generated by `.github/scripts/generate_session_context.py` (`--check` in CI) and covered by `test-hooks.sh`.
- **`/dotnet-init` installs the rules.** A new step copies the kit's 8 rules into the project's `.claude/rules/`, so they load in full every session and for teammates without the plugin. Existing files are never overwritten without asking.
- **Weekly freshness check** (`.github/workflows/freshness.yml`). Every Monday it checks the package versions the docs mention against NuGet and compile-checks the marked C# samples (`.github/scripts/check_package_freshness.py`, `compile_samples.py`, `.github/samples/`), then opens or updates a `content-freshness` issue, and closes it once everything passes.
- **EF Core 10 reference** (`skills/ef-core/references/ef-core-10.md`): named query filters, `LeftJoin`/`RightJoin`, complex types, `ExecuteUpdateAsync` with a regular lambda, parameterized collections, and what changes in EF Core 11. The PostgreSQL samples were compiled and run against PostgreSQL 17; the SQL Server ones are compile-checked.
- **Issue templates**: "Wrong or outdated guidance" (asks for the skill, what it said, and a source for the correct answer), a bug report, and a link to Discussions for questions.
- **Size budgets in CI.** `.github/scripts/check_budgets.py` fails the build when a knowledge skill passes 400 lines, a workflow skill 200, a rule 100 (or all rules 600), a `references/` file 600, or a skill or agent description 1024 characters (it warns above 600). It prints the largest files and the total description characters, which is the always-loaded cost of the kit.
- **Slop guard hook.** `hooks/post-edit-slop-guard.sh` runs after Edit, Write and MultiEdit on a `.cs` file and blocks shortcuts in the lines the edit added: `#pragma warning disable` with no reason, skipped tests, `Assert.True(true)`, empty `catch` blocks and `NotImplementedException` stubs in production code. Violations already in the file never block. `CWM_SLOP_GUARD=warn` reports without blocking, `CWM_SLOP_GUARD=off` disables it. Covered by `test-hooks.sh`.
- **Router snippet.** `docs/router-snippet.md` is a generated topic-to-skill index to paste into a project's `CLAUDE.md` or `AGENTS.md`. `.github/scripts/generate_router_snippet.py` rewrites it; `--check` runs in CI and fails when it is stale.
- **Generated Cursor rules.** `.cursor/rules/dotnet-rules.md` is now generated from `.claude/rules/` by `.github/scripts/generate_cursor_rules.py`; `--check` runs in CI and fails when the file is stale.
- **`workflow` rule** (`.claude/rules/workflow.md`): MCP-first navigation, subagent and model selection, conventional commits, hook discipline. Replaces the `agents`, `hooks` and `git-workflow` rules.
- **Version bump script.** `.github/scripts/bump_version.py <x.y.z>` updates the plugin, marketplace and Kimi manifests and cuts the `[Unreleased]` changelog section in one step (`--dry-run` prints the diff). Documented in CONTRIBUTING.md.
- **`modular-slices` skill**: the new default architecture, a modular monolith whose modules are built from vertical slices. Covers two projects per module (`<Module>` + a reference-free `<Module>.Contracts`), `Features/<VerbPhrase>/` folders, `IModule` / `IEndpoint` / `IHandler` discovery (`builder.AddModule<T>()`, `app.MapModules()`), one schema per module through a `ModuleDbContext` base, ProblemDetails with stable `<module>.<reason>` codes, and permissions per endpoint. Its `references/` hold copyable code for the building blocks, the per-module outbox and inbox, architecture tests that prove their own rules, and the integration-test setup
- **ADR-008: Modular slices as the default architecture.** Explains why handlers return `TypedResults` unions instead of `Result<T>`, why there is no mediator, and why contracts projects carry the module boundary. Supersedes ADR-002 for HTTP handlers and the `IEndpointGroup` convention; ADR-001 and ADR-002 are marked superseded
- **Kimi Code plugin** (#39, #40) — `.kimi-plugin/plugin.json` lets Kimi Code install the kit with `/plugins install https://github.com/codewithmukesh/dotnet-agent-kit`. It loads the skills, auto-discovers the agents, and registers the Roslyn MCP server. CI now checks its version and component counts alongside the Claude Code manifests, so it cannot drift on a release
- **Real Claude Code A/B for the navigator** (`mcp/CWM.RoslynNavigator/bench/ab/`): runs each question as a fresh headless `claude -p` session with and without the navigator, records time, tokens, cost and tool calls from the session itself, and scores accuracy with a blinded judge. On 55 questions across five open-source solutions (9 to 270 projects): 734 s → 502 s (−32%), tool calls 137 → 62, $2.37 → $2.08, accuracy 61 → 92. The README benchmark section now leads with these measured results instead of the earlier modelled token estimate
- **3 new MCP tools (23 → 26) and fuzzy search**, 24 after the two removals under Removed; the top items from a comparison against ~15 other Roslyn/C# MCP servers:
  - **`get_symbol_at`** — file + line + identifier text (or column) → the resolved symbol, its signature, declared type and nullability, definition, and a stable `SymbolId`. Every tool that takes a symbol name now also accepts a `SymbolId` (`M:`, `T:`, … documentation-comment IDs), so an agent can chain calls without ambiguity
  - **`preview_rename`** — what a rename would change, line by line, plus the compile errors it would introduce. It runs Roslyn's renamer on an immutable copy, so it never touches the workspace or disk
  - **`get_workspace_status`** — load health per project (failed to load, no documents, missing references, missing analyzers), warm-up progress, loaded solutions. Any empty result from a partially loaded workspace now carries a `WorkspaceWarning`, so "0 results" can't be mistaken for a complete answer
  - **`find_symbol` `match`:** `exact` (default) | `prefix` | `camelhump` | `substring`, ranked, each result with a `SymbolId`. `SymbolNotFound` errors now suggest up to 5 `DidYouMean` names
- **The Roslyn navigator loads several solutions at once** (#16) — for microservice repos where one feature spans several `.sln`/`.slnx` files. Repeat `--solution`, or pass `--all-solutions` to load every solution found within the discovery depth (and one from each MCP root). All solutions share one workspace, so every tool works across them with no new parameters, a library shared by several solutions loads and compiles once, and `find_references` follows calls across solution boundaries. `get_project_graph` lists the loaded solutions and which solution(s) each project belongs to. Single-solution behaviour and output are unchanged
- **General .NET apps are first-class** (#34) — the kit was web-API shaped; console tools, CLIs, and desktop apps now get the same depth. Every code example was compile-checked against the current packages
  - **4 new skills (48 → 52):** `console-cli` (System.CommandLine 2.0 stable, Generic Host in console apps, exit codes, stdout/stderr discipline, Ctrl+C, dotnet tools, `dotnet run app.cs`), `desktop-mvvm` (CommunityToolkit.Mvvm 8.4 partial properties and async commands across WPF, Avalonia, WinForms, MAUI), `avalonia` (Avalonia 12: compiled bindings on by default, ControlThemes, trim-safe view location, AOT), `native-aot` (PublishAot, source generators, fixing IL2xxx/IL3xxx warnings, when not to use AOT)
  - **`app-engineer` agent (10 → 11)** for console, CLI, and desktop work
  - **2 new templates (5 → 7):** `console-cli` and `desktop-app`
  - **`/dotnet-init` detects Console, CLI tool, Desktop, and Library projects** and asks questions that fit them instead of web-API architecture questions
- **ADR-007** — why the Bash guard parses commands instead of matching text, the alternatives rejected, and the two-directional test every new rule needs
- 42 hook behavior tests covering both directions of each guard rule: the destructive command blocked, and a benign command that merely mentions it allowed
- **`hooks/pre-bash-guard.sh` guards resources shared across the machine**, not just the working tree — on a developer box running several agents, or any shared build host, these reach past the current project:
  - `pkill` and `killall` match by name or pattern, so they reap every match on the machine. `kill` is blocked when its target is not a numeric PID, a job spec, or a `$VAR` holding one — `kill $(pgrep -f MyApp)` kills whatever else matched
  - `dotnet build-server shutdown` stops the MSBuild, Razor and VB/C# compiler servers for every process on the machine, not just the current build
  - Recursive deletes of `~/.nuget`, `~/.dotnet`, `~/.templateengine` and `~/.local/share/NuGet`, with or without `-f`. `rm -rf ~/.dotnet/bin` was previously allowed outright, since the target ends in `bin`

### Changed
- **`/verify security` has 7 layers instead of 6.**
  - Object-level authorization (IDOR) joins the auth layer.
  - The CORS layer becomes "transport and hardening": forwarded-headers trust, HSTS, detailed errors, body limits and security headers.
  - A new rate-limiting layer is added.
  - The code reviewer checks the same things, and `security.md` gains three rules.
- **Aspire 17 AppHosts** in the `aspire` skill, the modular-slices hosts reference, the knowledge docs and the modular-monolith template.
  - They now use a `Microsoft.NET.Sdk` project with `Aspire.Hosting.Dotnet`, add projects by path with `AddDotnetProject`, and start with `aspire run`.
  - `Aspire.AppHost.Sdk`, `AddProject<T>` and `AddCSharpApp` are deprecated in 17.0 (ASPIRE012).
- **Rate limiting moved into its own skill.** `minimal-api` and `resilience` point to `rate-limiting` instead of carrying their own snippets, so routing doesn't split between three skills.
- **`docs/skill-benchmark-report.md` is regenerated** for the current 37 skills. It replaces the March snapshot of 47 skills, which praised Wolverine. Ratings are backed by eval scores where they exist.
- **The format hook stops at the repository root** when looking for a project, and lists directories with a glob instead of `find`. Walking up through a large folder such as a busy `%TEMP%` took tens of seconds in Git Bash.
- **Formatting runs once per turn, not after every edit.** `post-edit-format.sh` now only queues the edited `.cs` file (milliseconds) and a new Stop hook, `stop-format.sh`, formats the turn's files with one `dotnet format` (or CSharpier) call per project. Each per-edit format took about 4 s, so a 15-edit turn waited about a minute; now it waits about 6 s once. `CWM_POST_EDIT_FORMAT=edit` restores per-edit formatting, `=off` still disables it. The shared logic is in `hooks/format-lib.sh` and works on the bash 3.2 macOS ships.
- **`/dotnet-init` and `/doctor` are slash-only** (`disable-model-invocation`), like `/wrap-up`: you type them, and their descriptions are no longer loaded into every session. `check_budgets.py` reports always-loaded cost without slash-only skills (13.7k characters for the 31 model-loadable skills and 3 agents), and the router snippet lists them as typed commands.
- **Other platforms are labelled honestly.** The README and reference say Claude Code is the only platform the evals and hook tests cover; Cursor, Codex, OpenCode and Kimi configs are kept in step by CI but not tested end to end.
- **The Roslyn navigator starts with no install step.** The plugin's `.mcp.json` (and the Kimi, OpenCode and generic MCP configs) run `dotnet dnx CWM.RoslynNavigator@<version> --yes`, which fetches and runs the pinned package on .NET 10. `dotnet tool install` is no longer required. `bump_version.py` moves the pins with the version, and CI fails when a pin and the navigator csproj disagree.
- **Skill and agent descriptions cut by 39%** (23.4k to 14.3k characters, about 2.3k fewer tokens loaded every session). Each keeps its trigger phrases and a "Do NOT use" line naming the neighbouring skill.
- **README rewritten** around install, what you get, and the eval and benchmark numbers (42 KB to 12.5 KB). Reference tables moved to `docs/reference.md`.
- **Package guidance pins Microsoft packages on net10.0.** A plain `dotnet add package` now resolves 11.x, which needs net11.0 and fails restore on net10.0. `ef-core`, `architecture-advisor`, `modular-slices` and the package guide now say to find the newest 10.0.x with `dotnet package search --exact-match` and pass it to `--version`. The `packages` rule says "exact version, never a floating `10.*`" in its lead line, so the session digest carries it; in the evals, answers without the plugin floated `10.*` every time.
- **`ef-core` answers a repository request with the `DbContext` version first** and asks before writing a wrapper, instead of building one "as requested".
- **One version for the kit and the navigator.** Kit and CWM.RoslynNavigator now share a single version, starting at 0.15.0 (the navigator skips 0.14.0 to line up). `bump_version.py` also bumps the navigator csproj, CI fails when the five version locations disagree, and each release gets one `v<version>` tag and one GitHub release instead of separate `roslyn-navigator-v*` tags.
- **Correctness pass against current .NET (Phase A).** `knowledge/dotnet-whats-new.md` is rewritten for .NET 10 LTS (baseline) and .NET 11 GA (STS), with support dates (.NET 8 and 9 ended 2026-11-10) and guidance on when to move to net11.0. `modern-csharp` gains a C# 15 section (unions, `closed`, extension indexers, collection expression arguments) marked as net11.0-only. `aspire` and the package guide now say "Aspire" and cover Aspire 17 (`AddCSharpApp` and `Aspire.AppHost.Sdk` obsolete). Hardcoded package versions removed from `project-structure`; Testcontainers examples use the image-taking builder constructor (`new PostgreSqlBuilder("postgres:17")`); `caching` and ADR-004 agree that HybridCache is the `Microsoft.Extensions.Caching.Hybrid` package; MediatR is described by its licence, pointing to Mediator or hand-written handlers; `migrate` and `breaking-changes` note .NET 8/9 end of support and add a 10 to 11 pointer; version-trivia asides trimmed
- **Default architecture is now modular slices.** The `architecture-advisor` starts from it for business applications and uses the questionnaire to switch to single-project VSA (one business area), Clean Architecture or DDD when they fit better. The `architecture` rule replaces the `IEndpointGroup` convention with one `IEndpoint` per feature plus module discovery. The `modular-monolith` template is rebuilt around modular slices, `web-api` uses the same `IEndpoint` + `IHandler` + `TypedResults` conventions without the module split, and `scaffold` generates the modular-slices feature shape by default. `vertical-slice` is now the option for small single-module apps
- **Error handling defaults to `TypedResults` unions and ProblemDetails with stable error codes.** HTTP handlers return `Results<Created<T>, ProblemHttpResult>` and the like, built with a `Problems` helper; exceptions are caught only at the boundary. `Result<T>` stays documented for non-HTTP and domain code (`error-handling` rule and skill)
- **Messaging defaults to a built-in per-module outbox and inbox** with a background worker, plus Hangfire or a `BackgroundService` for scheduled work. Wolverine is no longer recommended anywhere. For external brokers the kit points to the Azure Service Bus or RabbitMQ clients, or MassTransit with a note that v9 and later need a commercial licence (`messaging` skill, `package-recommendations`, `worker-service` template)
- **The kit is now dotnet-agent-kit** (was dotnet-claude-kit). It runs in Claude Code, Kimi Code, Cursor, Codex and OpenCode, so the name no longer ties it to one agent. The GitHub repository, the plugin and marketplace IDs, and the docs all use the new name; old GitHub URLs redirect. **Existing Claude Code installs must reinstall once**, because the plugin ID changed: `/plugin uninstall dotnet-claude-kit@dotnet-claude-kit`, `/plugin marketplace remove dotnet-claude-kit`, `/plugin marketplace add codewithmukesh/dotnet-agent-kit`, `/plugin install dotnet-agent-kit@dotnet-agent-kit`. Skills are now namespaced `dotnet-agent-kit:`. The `CWM.RoslynNavigator` package is unchanged

### Changed (navigator)
- **Two tools merged away (26 to 24).** Navigator tools shrink the definitions every request pays for.
  - **`get_symbol_at` is now `get_symbol_detail`.** One tool resolves a symbol by name or SymbolId (`symbolName`, as before) or by position (`file` + `line`, plus the identifier `text` or a `column`, with `occurrence`). Pass one or the other; both returns `InvalidArgument`. Both modes return the same record: kind, signature, parameters, declared type and nullability, accessibility, XML doc summary, definition (`File`/`Line`, `metadata` + `Assembly` when not in source), `SymbolId`, `IsGenerated`. Position lookups also report `Token`/`TokenLine`/`TokenColumn`, `IsDeclaration`, and the expression type and flow nullability. Error contracts are unchanged (`SymbolNotFound` with suggestions, `AmbiguousMatch` with candidates, `FileNotFound`, workspace status). **Migration:** replace `get_symbol_at(file, line, text, column, occurrence)` with `get_symbol_detail` and the same arguments; read `File`/`Line` where you read `DefinitionFile`/`DefinitionLine`, `TokenLine`/`TokenColumn` where you read `Line`/`Column`. Name lookups lose `ReturnType` (use `DeclaredType`, which also covers fields, events, and locals) and report `metadata` instead of `unknown` for symbols outside source.
  - **`get_token_savings` is removed.** Use the `CWM.RoslynNavigator.Stats` CLI (`dotnet run --project mcp/CWM.RoslynNavigator/stats/CWM.RoslynNavigator.Stats.csproj -- --repo <name>`), which reports the same per-repository figures and the leaderboard, and also aggregates across repositories. Telemetry collection (`CWM_ROSLYN_TELEMETRY=on`) is unchanged. The `/token-report` skill was later folded into the navigator README ("Measuring token savings").
  - Needs a `CWM.RoslynNavigator` version bump before the next NuGet release.

### Removed
The kit is consolidated from 53 skills, 11 agents and 10 rules (598 lines of rules) to **33 skills (10 slash-command workflows), 3 agents and 8 rules (233 lines)**. Fewer, larger skills cut the always-loaded description surface and remove routing collisions between near-duplicates. The content moved rather than disappeared (see Migration).
- **8 agents removed:** `dotnet-architect`, `api-designer`, `ef-core-specialist`, `test-engineer`, `devops-engineer`, `security-auditor`, `performance-analyst`, `app-engineer`. Their knowledge already lived in skills; the agents only repeated it. Kept: `code-reviewer` (read-only, now also covers security and performance review), `build-error-resolver`, `refactor-cleaner` (isolated worktree)
- **20 skills removed or merged:** `scalar`, `api-versioning`, `httpclient-factory`, `serilog`, `container-publish`, `avalonia`, `clean-architecture`, `ddd`, `vertical-slice`, `project-structure`, `project-setup`, `health-check`, `security-scan`, `arch-check`, `plan`, `checkpoint`, `convention-learner`, `outdated`, `workflow-mastery`, `token-report`
- **3 rules removed:** `agents`, `hooks`, `git-workflow`, merged into the new `workflow` rule. Rules total 233 lines, down from 598
- **`get_symbol_at` and `get_token_savings`** MCP tools (see Changed (navigator))

### Migration
Anything that referenced a removed name should use the replacement. Slash commands keep working through the new modes.

**Skills and commands**

| Old | New |
|---|---|
| `scalar` | `openapi` |
| `api-versioning` | `minimal-api` |
| `httpclient-factory` | `resilience` |
| `serilog` | `logging` |
| `container-publish` | `docker` |
| `avalonia` | `desktop-mvvm` |
| `clean-architecture`, `ddd`, `vertical-slice`, `project-structure`, `project-setup` | `architecture-advisor` (as `references/`) |
| `/health-check` | `/verify health` |
| `/security-scan` | `/verify security` |
| `/arch-check` | `/verify architecture` |
| `/plan` | `/spec` (asks questions until agreed, then writes the implementation plan) |
| `/checkpoint` | `/wrap-up checkpoint` |
| `convention-learner` | `instinct-system` |
| `/outdated` | `/migrate packages` |
| `workflow-mastery` | `docs/claude-code-workflow.md` |
| `/token-report` | "Measuring token savings" in `mcp/CWM.RoslynNavigator/README.md` |

**Agents**

| Old | New |
|---|---|
| `dotnet-architect` | `architecture-advisor` skill |
| `api-designer` | `minimal-api` and `openapi` skills |
| `ef-core-specialist` | `ef-core` skill |
| `test-engineer` | `testing` and `tdd` skills |
| `devops-engineer` | `docker`, `ci-cd` and `aspire` skills |
| `security-auditor` | `/verify security` and the `code-reviewer` agent |
| `performance-analyst` | `code-reviewer` agent and `caching` skill |
| `app-engineer` | `console-cli` and `desktop-mvvm` skills |

**Rules**

| Old | New |
|---|---|
| `agents.md`, `hooks.md`, `git-workflow.md` | `workflow.md` |

**MCP tools**

| Old | New |
|---|---|
| `get_symbol_at` | `get_symbol_detail` (same arguments) |
| `get_token_savings` | `CWM.RoslynNavigator.Stats` CLI |

If you copied the old rules into a project's `.claude/rules/`, delete `agents.md`, `hooks.md` and `git-workflow.md` and copy `workflow.md` in their place.

### Performance
Measured on a 39-project, 3,750-document solution (warm workspace, second call):

| Tool | Before | After |
|---|---|---|
| `find_dead_code` (default) | 22.8s | 2.1s |
| `get_test_coverage_map` | 10.0s | 0.04s |
| `detect_circular_dependencies` (types) | 14.4s | 0.1s |
| `detect_antipatterns` | 2.1s | 0.6s |
| `get_endpoint_map` / `get_di_registrations` | 0.66s / 0.57s | 0.08s / 0.09s |
| `resolve_stack_trace` (90 frames) | 47ms | 3ms |

- **Scan tools walk declarations only.** `GetDeclaredSymbol` on every node forced Roslyn to bind every method body just to find types and members
- **Dead-code pre-filter is one pass.** It used to run `IndexOf` over every file's text for every candidate (quadratic); now it uses a single identifier index with the same rule
- **Test projects are detected from metadata references** instead of compiling every project (22s → 9ms cold)
- Anti-pattern, endpoint, and DI scans run files in parallel with deterministic output order; stack traces resolve each distinct method once
- `get_test_coverage_map` no longer counts anonymous types and tuples as untested production types, which had deflated the percentage
- The navigator's own test suite shares one solution fixture (~26s → ~15s)

### Testing (navigator)
- **604 → 860 tests**, line coverage 79.5% → 81.6% with an 80% floor enforced in CI, and the suite runs on Windows, macOS, and Linux
- **Every tool is contract-tested automatically by reflection:** not-ready and error states, and prompt cancellation, so a new tool can't ship without them
- **End-to-end over real MCP stdio:** the built server is spawned, `tools/list` must match the assembly, and every tool is called with valid and invalid arguments
- **Response and schema snapshots** catch silent contract changes (renamed fields change how agents call tools)
- **Scale tests on generated 50/200/500-project solutions** with relative time budgets, response-size and memory ceilings, in a separate CI job. At 500 projects, load takes 45s and the heavy tools stay under 130ms except `find_dead_code`
- TestData is isolated from the server's own build files, and the sample gained a test project so the coverage map's scan path runs
- **Ready as soon as the solution opens** (20–29s → 8–10s on the same solution). Compilations now warm in the background at full parallelism, and cold symbol lookups compile projects concurrently. The 50-project lazy-load threshold is gone because every size now warms in the background
- **New files no longer force a full reload.** A new `.cs` file in an SDK-style project is added in place on the next call (~1.5s, previously a 14–16s blocking reload after up to 60s). Projects with custom compile items still fall back to a reload. Files a project excludes no longer trigger a reload every 60 seconds
- **Per-call change detection** uses directory listings instead of statting every document (~110ms → ~10ms per call). Deleted files are now dropped instead of lingering in results
- Opt-in telemetry does its measuring off the request path (first recorded call 75ms → ~0ms)
- **Large solutions load through several build hosts.** Almost all of a large load is MSBuild evaluating projects one at a time in one build host (OrchardCore: 47 of 53s). For solutions with 12+ projects the server now splits the project-reference graph into groups and loads each in its own build host, when the graph predicts at least a 1.8× gain. ABP 74s → 53s, eShop 7.2s → 4.5s. OrchardCore stays on one host because its web project references 228 of its 257 projects. Automatic mode allows one host per 4 cores and per 8 GB of RAM; `--load-parallelism N` overrides it
- **One target framework per multi-targeted project.** The highest `netX.Y` instance is kept, plus any other instance a kept project references or that compiles a file the primary does not. ABP drops from 690 projects / 15,212 documents to 271 / 6,207, server peak memory 1,613 → 1,176 MB, and the 12 benchmark tasks cost 199k → 103k tokens. Code under `#if` for a dropped framework is not indexed; `--all-target-frameworks` restores the old behaviour
- **Smaller, faster tool responses.** Across the five benchmark solutions the 12 benchmark tasks now cost far fewer tokens: clean-architecture 3.3k → 2.8k, eShop 16.3k → 9.5k, jellyfin 28.4k → 23.8k, OrchardCore 101k → 43.7k, ABP 199k → 30.9k
  - `get_project_graph` is one entry per csproj with relative paths and only the references the csproj declares (Roslyn reports the transitive closure), paged at 100, with new `summary` and `project` parameters. ABP 173k → 7.8k tokens
  - `analyze_change_impact` no longer cascades from an interface member to every sibling implementation (a `Dispose` in OrchardCore searched 855 definitions): 54s → 1.2s cold, and the reference count is now correct (2,413 → 342). The caller walk runs in parallel with a 2,000-search cap that sets `Truncated`
  - `find_dead_code` checks each candidate's references in its own file instead of a solution-wide search per candidate: 8.7s → 0.24s on the 500-project scale test, OrchardCore 4.6s → 0.9s cold
  - `detect_antipatterns` scans every file in one parallel pass, skips EF checks in projects with no `DbSet`, and lists each rule's message and suggestion once (ABP 3.0s → 0.4s cold, ~12k → ~7k tokens)
  - File-scope `get_diagnostics` uses the file's own semantic model, falling back to the cached project compilation only for project-wide warnings (ABP 855 → 113ms cold)
  - Every tool shares one source-generated serializer that omits nulls and default flags (another 3–5% of tokens)
- **Large solutions are ready in seconds on the second start.** The result of the MSBuild load is saved to a persistent cache (`%LOCALAPPDATA%/cwm-roslyn-navigator/cache`, `~/.cache` on Linux, `~/Library/Caches` on macOS), keyed on the content of every solution, project, `Directory.*`, `global.json` and `NuGet.config` file plus restore output, SDK and navigator version. On a hit the server is Ready straight away, then re-runs the real load in the background and swaps it in only if something changed. OrchardCore 58.5s → ~3s, ABP 99.8s → 2.5s, and all compilations warm in 10–12s and 5.5s. `get_workspace_status` reports where the snapshot came from and how verification went, `--no-load-cache` turns it off, and `CWM_ROSLYN_CACHE_DIR` moves it. Corrupt entries, concurrent writers and unwritable folders fall back to a normal load
- **Tool definitions cost half as many tokens.** Every request carries all 26 tool definitions, so their size is paid on every turn of every session. Descriptions now say what each tool returns and which neighbour to use instead. Conventions shared by every tool (symbol name forms, file matching, paging fields) are stated once in the MCP server instructions instead of 26 times, and optional parameters no longer carry `["string","null"]` schemas. About 8,000 → 4,100 estimated tokens, held in place by a budget test
- A `Load profile` log line breaks Ready time into MSBuild, merge, and post-load steps, and the pre-Ready file-timestamp snapshot reads folders in parallel (ABP 0.6s → 0.1s)

### Fixed (navigator)
- **Large results were cut off or saved to a file instead of answered.** Claude Code writes any MCP result over 50,000 characters to a file, and fixed caps of 50–100 entries hid most of a large answer. Every list tool now fits its page to 30,000 characters, takes `offset` and returns `NextOffset`, and four tools take `format` (`auto` switches to compact per-file strings with per-project counts when the full entries would not fit). ABP's 525 `ITransientDependency` usages come back in three pages instead of 50 rows and a file, OrchardCore's 524 `IShape` usages in one call, and `get_project_graph` lists one `Project -> Refs` line per project (all 270 ABP projects in one call)
- **`get_endpoint_map` missed controllers that derive from a base controller.** Only the class's own declaration was checked, so Jellyfin (controllers on `BaseJellyfinApiController`) reported 1 endpoint instead of 422. Base classes in any file now count, `[Route]` and `[Authorize]` are inherited, and stacked HTTP attributes, `[action]` and `~/` routes are handled
- **Derived types, implementations, overrides and callers stopped at one target framework.** When a project loads as more than one framework, Roslyn's searches did not cross between them, so `AbpModule` showed 3 derived types instead of 317. Those searches now start from every framework's copy of the symbol
- **`resolve_stack_trace` gave declaration lines for traces without line numbers.** Each frame now points at the line that calls the next frame down, and `LineSource` says where the line came from (`trace`, `call` or `declaration`)
- `get_di_registrations` reports `AddSingleton<IFoo>(instance)` as an instance registration instead of the interface itself, and `get_workspace_status` uses relative paths in load messages (OrchardCore 53.8k → 29.9k characters)
- **Multi-targeted projects returned duplicate results.** Roslyn loads one project per target framework, so eShop `find_references IBasketService` reported 200 results (truncated) for 8 real locations, and ABP `find_symbol AbpException` returned 5 identical entries. Results are now merged by location before counting and capping, with `TargetFrameworks` listed only for code that exists in some frameworks but not others. `find_callers` also stopped labelling another framework's copy of the target as an interface call
- **`find_dead_code` skipped every candidate in a multi-targeted project.** Its name pre-filter treated each framework's copy of a file as a separate file. eShop now reports 17 findings instead of 3, and ABP 78 instead of 51
- **`find_implementations` crashed on fresh clones** with `Unexpected value 'UnresolvedAnalyzerReference'` when an analyzer project had not been built yet (jellyfin, OrchardCore). Unresolved analyzer references are now removed from the snapshot after every load, which changes no answer since they never reach a compilation, and `get_workspace_status` lists each one with a hint to build it
- **Unknown option values silently meant "everything".** `get_diagnostics scope="galaxy"` returned the whole solution's diagnostics, and `find_dead_code scope="Project"` missed a case-sensitive check and scanned everything. Seven tools now reject unknown values with `InvalidArgument`, and a file or project filter that matches nothing returns `FileNotFound`/`InvalidArgument` instead of an empty result
- **Tool calls stalled or returned `Loading` during reloads.** After the first load, a `.csproj`/`Directory.*` change now reloads in the background while calls keep answering from the previous snapshot (flagged with a `WorkspaceWarning`), then swaps atomically. Racing callers share one reload, a failed reload keeps the last good snapshot, and old workspaces are disposed only when their last call finishes. Over real stdio with a csproj edit every 7s: 98% → 100% of calls answered, worst call 8.3s → 14ms, 24 → 7 loads for 6 edits
- **Nested build files were never watched.** `Directory.Build.props`/`.targets`, `Directory.Packages.props`, `global.json`, and `NuGet.config` are now watched in every folder from each project up to the root, as MSBuild resolves them, and so are the `.sln`/`.slnx` files themselves
- **MCP roots were one-shot.** Discovery retries when no root has a solution yet, `roots/list_changed` is handled, and an explicit `--solution` always wins
- **The background file scan followed symlinks and junctions** (a junction loop produced 200 paths for one file) and walked `bin/`, `obj/`, `node_modules`, and dot-folders. A cancelled load no longer shows up as `Error`, and path comparisons are case-sensitive on Linux
- **`find_callers` missed every caller that went through an interface.** Roslyn reports a call made through `IOrderRepository.GetByIdAsync` as an *indirect* caller of `InMemoryOrderRepository.GetByIdAsync`, and both `find_callers` and `analyze_change_impact` discarded indirect callers, which in a DI codebase is nearly all of them. They are now included and labelled `Via: interface | base | implementation` with the member they dispatch through, and change impact counts them
- **File/line hints did not resolve an ambiguous name on Windows.** The `File` an `AmbiguousMatch` candidate reports used `/`, the hint matcher compared with raw `EndsWith`, so passing it back failed on Windows, and `Service.cs` also matched `OrderService.cs`. Hints now match on directory boundaries with normalized separators
- **Dependent projects saw stale compilations after an edit.** The custom compilation LRU evicted only the edited project, so projects referencing it kept the previous snapshot's compilation and reported stale diagnostics and symbols. The cache bounded no memory anyway (Roslyn keeps compilations alive through the `Solution`), so it is removed and compilations come straight from the current snapshot

### Fixed
- **Skill counts.**
  - The README said "Skills (33)" and the shorthand guide "Skills (33 total)", while the other docs said 34.
  - The shorthand guide was also missing `/doctor`.
  - The kit now has 37 skills: 26 knowledge and 11 workflows.
- **`authentication` taught Program.cs group wiring** (`app.MapGroup(...).MapAdminEndpoints()`), which the architecture rule forbids. Endpoints are now protected inside their `IEndpoint`.
- **modular-slices references.**
  - The internals-stay-internal architecture rule flagged EF Core migrations, which are generated `public`.
  - Test classes sharing one database raced on resets unless in-assembly parallelization was turned off. Both were found by building the starter.
- **The Roslyn navigator on NuGet fell behind the source** (#41) — publishing was a manual `workflow_dispatch` with a typed-in version, so 0.9 to 0.12 were never released and `dotnet tool install -g CWM.RoslynNavigator` still installed 0.8.0. The workflow now runs when the csproj `<Version>` changes on `main` and publishes any version NuGet.org does not have yet; the csproj is the only place the version lives. Navigator releases are tagged `roslyn-navigator-v*` so they no longer share the `v*` tags of kit releases
- **`hooks/pre-bash-guard.sh` now matches command words, not command text** — the guard grepped the raw command string, so it blocked commands that merely *mentioned* a destructive one: a `grep` searching for `rm -rf`, a `#` comment describing an old cleanup, `git log --grep='git reset --hard'`, `echo`ing docs about force push, and any heredoc script body containing the phrase. It now splits the command on `;`, `&&`, `||`, `|`, newlines and grouping, and matches only each segment's command word — taken after stripping `VAR=value` assignments, `sudo`/`env`/`command`/`nohup`, and any leading path, so `/bin/rm` still reads as `rm`
  - Quoted strings, comments, and heredoc bodies are data and never trigger a rule
  - Coverage went up rather than down: `sudo rm -rf`, `xargs rm -rf`, `find -exec rm -rf`, `$(...)` and `` `...` `` bodies, and combined `sh -c` flag spellings (`-lc`, `-cx`, `-ec`) are now recognised — an exact `-c` token match had been one letter away from a bypass
  - Parsing runs in-process instead of spawning six `echo | grep` pipelines, so a typical command costs ~15ms instead of ~79ms
- **`rm -rf` with no visible target is blocked again** — after the command-word parse, `xargs rm -rf` and `find … -exec rm -rf {} +` had no target the guard could see, so the allowlist loop never ran and the command passed. Paths fed from stdin or `{}` are unknowable, so a forced recursive `rm` without explicit targets now blocks
- **`hooks/post-edit-format.sh` formatted nothing on Windows** — `dotnet format --include` takes a cwd-relative path and the project argument must be a native path under Git Bash; either mistake was a silent no-op. A failed `dotnet format` is now printed instead of discarded (the hook still exits 0)
- **`hooks/post-edit-format.sh` fought CSharpier** (#37) — in a repository formatted with CSharpier, the hook ran `dotnet format` after every edit, the two disagreed on indentation, and `dotnet csharpier check` failed on files only the hook touched. The hook now detects CSharpier walking up from the edited file (a `.csharpierrc*` file, or a `csharpier` entry in `dotnet-tools.json` or `.config/dotnet-tools.json`) and runs `dotnet csharpier format <file>` instead. `CWM_POST_EDIT_FORMAT=off` disables the hook, since Claude Code cannot turn off a single plugin hook
- **`get_diagnostics` file scope no longer returns an empty result for a file it never checked** (#35) — a path matching no document now returns the same `FileNotFound` error as `get_file_outline`, `./` prefixes and backslashes resolve, and a bare name matching several files returns diagnostics for all of them instead of silently using the first. Both tools share one resolver that matches on directory boundaries, so `Program.cs` no longer matches `MyProgram.cs`. `get_file_outline` returns `AmbiguousMatch` with candidates when a name matches more than one file (a multi-targeted project's file still counts as one)
- **`get_di_registrations` reported 0 on Prism, Autofac, and other containers** (#31) — Prism `IContainerRegistry` and Autofac `ContainerBuilder` registrations are now analysed (matched by resolved receiver type, never by method name alone), including duplicate and captive-dependency checks. Calls into containers the tool cannot map (DryIoc, Unity, Castle Windsor, SimpleInjector, Ninject, Lamar, and others) are counted in a new `Note`, so a zero never reads as "no DI" when it isn't
- **The navigator locked analyzer and source-generator DLLs in `~/.nuget/packages`** (#25) — a long-lived server held them open (dotnet/roslyn#78196), so `dotnet restore` failed with "Access to the path is denied" after a package upgrade until the process was killed. Analyzers now load from per-process shadow copies through a MEF-exported `IAnalyzerService` that wraps Roslyn's default loader, so generators and dependency resolution behave as before. Copies left by dead processes are cleaned up on the next start
- **NU1902 on every build** — `Microsoft.SourceLink.GitHub` 8.0.0 pulled in `Microsoft.Build.Tasks.Git` 8.0.0 with a known advisory; bumped to 10.0.403
- **`.github/scripts/test-hooks.sh` reported false passes where `timeout` is absent** — the watchdog fallback backgrounds the hook, and bash gives an asynchronous command `/dev/null` for stdin unless it carries its own redirection. The hook under test read an empty payload, blocked nothing, and every case "passed". On macOS and minimal Linux images the whole pre-bash-guard suite was vacuous

## [0.14.0] — 2026-08-07

Completes the token-savings measurement: the in-session number now has a cross-repository aggregate behind it, and the one estimated input has a way to be measured.

### Added
- **`CWM.RoslynNavigator.Stats` CLI** — aggregates savings across every repository, with a tool leaderboard, separate miss-rate figures, and table / `--json` / `--markdown` output.
- **Transcript mining** — real measured token spend and adoption rate, read from Claude Code transcripts. Adoption needs no opt-in, so it is available even in repositories where telemetry was never enabled.
- **`stats calibrate`** — derives the bytes-per-token divisor from exact `count_tokens` results, with a seeded sample so a run can be reproduced and checked. Manual, and never invoked by the server, which stays offline.
- **`/token-report` skill (16 → 17 slash commands)** — runs both surfaces and states the three caveats that must accompany any quoted figure.

### Changed
- **The repository join reads `cwd` from transcript line content** instead of decoding the transcript directory name. The design flagged that decode as its most fragile part, and correctly: the encoding is lossy, and `dotnet-claude-kit` cannot be recovered from `C--Users-...-dotnet-claude-kit` because its hyphens are indistinguishable from path separators. The decode survives only as a fallback.
- **Adoption excludes repositories where the server was never used**, since including them would drag the aggregate down for reasons unrelated to the tools, and counts only Read/Grep/Glob calls that demonstrably targeted C#. That biases adoption upward, which the report discloses.
- **Reports distinguish "no data" from "data exists and the server was never invoked"** — very different findings that a single empty report would conflate.
- The Stats CLI mirrors the server's record type rather than referencing it, so a JSONL reader does not pull in the Roslyn workspace stack. A contract test round-trips a real server record through the mirror so the duplication cannot drift.

## [0.13.0] — 2026-08-07

Measures the kit's central claim instead of asserting it.

### Added
- **`get_token_savings` MCP tool (22 → 23)** in CWM.RoslynNavigator 0.11.0 — reports tokens saved in the current repository with a per-tool leaderboard and separate zero-result, not-ready, and error counts.
- **Opt-in local telemetry** (`CWM_ROSLYN_TELEMETRY=on`, off by default). Nothing is transmitted — there is no network call anywhere in the collection path, no identity, and no cross-machine correlation. Records are appended under `%LOCALAPPDATA%`, outside the repository, so there is nothing to gitignore and no way to commit usage data by accident.

### Changed
- **The savings baseline is the file-read floor**, not a hardcoded per-tool constant: the on-disk size of the source files each answer was actually derived from. Three rules keep it conservative and all three push the number down — a file counts once per session (without the tool it would have been read once and stayed in context), paths deduplicate within a call, and no call may claim more than the repository contains. Errors, zero-result calls, and calls made while the workspace was loading contribute nothing.
- **The bytes-per-token divisor is an uncalibrated estimate (3.5)** and every report says so, returning `DivisorCalibrated: false`. Calibration against measured token counts is deliberately deferred rather than quietly assumed.
- Collection hangs off a **single MCP call-tool filter** rather than a line in each of the 22 tool methods — verified available in the pinned SDK 1.4.1, resolving the design's open question. Every tool is measured including ones added later, with no per-tool line to forget.
- `get_public_api` and `get_type_hierarchy` now report the resolved type's `File` and `Line`. Useful independently, and it closes the only gap where a tool could not contribute a baseline.

## [0.12.0] — 2026-08-07

Roslyn Navigator correctness release. Symbol resolution, response contracts, and workspace reload behaviour are corrected, and two tools are added: stack trace resolution and change impact analysis.

### Added
- **2 new MCP tools (20 → 22)** in CWM.RoslynNavigator 0.10.0:
  - `resolve_stack_trace` — maps a .NET exception onto the solution. Undoes compiler rewrites for async state machines, lambdas, and local functions (the frames hardest to grep for), marks which frames are yours, and points at the topmost one in your own code
  - `analyze_change_impact` — "what breaks if I change this?" in one call: references grouped by project and by file, implementations and overrides that must change alongside a signature, transitive callers, assembly-boundary exposure, and a risk rating with its rationale
- **Container distribution** for the MCP server via SDK container publishing (no Dockerfile), removing the host-SDK and `DOTNET_ROOT` setup that trips up macOS and Linux installs

### Changed
- **CWM.RoslynNavigator 0.9.0 → 0.10.0 — symbol resolution and response-contract correctness pass**:
  - **Qualified symbol names now resolve.** Lookup accepted only a bare declared name, so `find_references("OrderService.CreateOrderAsync")` returned empty — indistinguishable from a symbol with no references
  - **Structured error codes replace empty results.** Nine tools returned an empty list for an unresolvable symbol, and ambiguity was resolved by `return symbols[0]` — a bare name matching several types answered about the wrong one with full confidence. Now `SymbolNotFound`, `AmbiguousMatch` (with candidates), `WrongSymbolKind`, `FileNotFound`, `NoSource`
  - **`Truncated` and `Limit` on every list response**, so truncation is stated rather than inferred from `Count` vs `TotalFound` — a comparison that is wrong when the result set is exactly the limit
  - **`IsGenerated` on navigation results**, so an agent does not edit a `.g.cs` file the next build overwrites
  - **`find_dead_code` grades against reflection.** A type resolved via `Type.GetType("...")` has zero references and was reported at high confidence; a name in any string literal now drops to `low`, and `AssemblyScanningDetected` flags solutions that register types by scanning
  - **Reloads only on real build-file changes.** csproj comparison was timestamp-only, so a branch switch re-evaluated MSBuild for identical content. Build files now carry a content hash, and `Directory.Build.props` / `Directory.Packages.props` / `Directory.Build.targets` / `global.json` / `nuget.config` are tracked — previously invisible despite governing every project beneath them
  - **Structural file scan moved to the background**, so no tool call pays for a recursive directory walk
  - **Fixed: compilation cache survived a reload**, leaving orphaned `ProjectId` entries pinning whole Roslyn compilations in memory
- **`hooks/pre-commit-antipattern.sh` rewritten** ([#23](https://github.com/codewithmukesh/dotnet-agent-kit/issues/23)) — the naive whole-file grep is replaced by a comment- and string-aware scanner (`hooks/lib/antipattern-scan.awk`) that mirrors the Roslyn detectors' rule IDs (AP001–AP004), severities, and `SourceKind` exemptions:
  - Only the lines a commit **adds** are checked — a legacy `DateTime.Now` no longer blocks unrelated edits to the same file
  - Comments, string, verbatim, and raw-string literals are stripped, tracking state across line boundaries
  - Generated files are skipped; test and migration sources are exempted per rule, matching `SourceClassifier`
  - `.Result` is reported only when the receiver is visibly task-like, so a domain `Result<T>` no longer trips the hook; `new HttpClient(handler)` is no longer reported
  - New: `// cwm:ignore [AP00n]` line suppression and `CWM_ANTIPATTERN_WARN_ONLY=1` report-only mode
  - Fixed a stale header comment that claimed the hook used `dotnet build` diagnostics

### Added
- **ADR-006** — Three-tier anti-pattern detection: why the pre-commit hook scans text, the Roslyn MCP is the authoritative pass, and analyzer packages are the team-wide gate; includes the process for adding a new rule
- `hooks/README.md` now documents the tier model, hook options, and the grep-vs-analyzer rationale

## [0.11.0] — 2026-07-22

Full-kit deep audit release: every skill, agent, rule, template, knowledge doc, hook, and the MCP server audited against current Claude Code docs and the mid-2026 .NET ecosystem, then fixed, modernized, and extended.

### Added
- **5 new MCP tools (15 → 20)** in CWM.RoslynNavigator 0.8.0, all read-only and capped:
  - `get_symbol_source` — bounded source of ONE member (doc comment + attributes included; types return signatures-only unless `includeBodies`; hard char cap with `Truncated` flag). Kills the "read the whole file for one method" token leak
  - `get_file_outline` — type/member skeleton of a file with line numbers, no bodies
  - `get_nuget_packages` — per-project PackageReference inventory, Central Package Management aware, no network calls
  - `get_endpoint_map` — Minimal API + controller route inventory with composed MapGroup prefixes and auth posture per endpoint (`authorized`/`anonymous`/`unmarked`)
  - `get_di_registrations` — DI map with lifetimes, duplicate registrations, and captive-dependency risks (singleton → scoped)
- **`/outdated`** — dependency health workflow: package inventory via `get_nuget_packages`, staleness + CVEs via the dotnet CLI, and a commercial-license trap screen (MediatR 13+, MassTransit 9+, FluentAssertions 8+, AutoMapper 15+)
- **`/arch-check`** — architecture conformance workflow: verifies dependency direction, layer violations, module boundary leaks, and cycles against the declared architecture (VSA, Clean, DDD, Modular Monolith) using project-graph analysis
- **Agent memory** — `memory: project` on code-reviewer, dotnet-architect, security-auditor, performance-analyst, and test-engineer so specialists learn project conventions across sessions
- **Read-only code reviewer** — `disallowedTools: Write, Edit` on code-reviewer; reviews can no longer modify code
- **Worktree-isolated cleanup** — `isolation: worktree` on refactor-cleaner
- **`.NET 11 Preview Watch`** section in `knowledge/dotnet-whats-new.md` (preview 6, GA Nov 10 2026, C# 15 union types/closed hierarchies/collection-expression arguments) with an explicit "don't generate net11.0/C# 15 code unless asked" guard, plus a 10 → 11 placeholder in `knowledge/breaking-changes.md`
- **CI hardening** — windows-latest hook-behavior job (Git Bash, real JSON payloads), shellcheck, docs-count consistency check (31 claims verified against the filesystem), cross-tool parity check, plugin/marketplace/CHANGELOG version-consistency check, cross-reference checks upgraded from warn to fail, YAML-parser-based frontmatter validation

### Fixed
- **`modern-csharp` taught pre-ship C# 14 extension-member syntax** — rewritten to the shipped `extension(Order order)` block form (this skill is the always-loaded baseline, so the error propagated everywhere)
- **Windows hooks were broken** — `post-edit-format.sh` silently no-opped on backslash paths and infinite-looped at drive roots; `pre-bash-guard.sh` over-blocked when jq was absent (the default on Windows) and wrote block reasons to stdout where Claude never saw them. All fixed and covered by the new Windows CI job
- **MCP server** — upgraded ModelContextProtocol 0.2.0-preview.1 → 1.4.1 stable; multi-target TFM misreport fixed (net10.0;net8.0 flavors now report correctly); workspace no longer bricks permanently after a transient reload failure (graceful status + 30s retry); `find_implementations` returned absolute paths; `find_dead_code` name-containment pre-filter upgraded to whole-identifier matching; uniform `maxResults` + `TotalFound` caps across all list-returning tools; `get_diagnostics` capped at 100 errors-first with per-severity totals; Central Package Management introduced; internal code now follows the kit's own rules (primary constructors, sealed, TimeProvider)
- **Skill correctness** — docker HEALTHCHECK no longer relaunches the app; opentelemetry setup no longer triggers the NotSupportedException its own anti-pattern warns about; testing fixtures use real xUnit v3 signatures (ValueTask); security-scan OWASP categories corrected and remapped to OWASP Top 10:2025; project-setup gutted to a tech-stack advisor (was a triple routing collision with dotnet-init/health-check); ddd/resilience/authentication/build-fix/dotnet-init sample-code errors fixed
- **Stale paths** — phantom `rules/dotnet/` references corrected to `.claude/rules/` in CLAUDE.md, CONTRIBUTING.md, `.codex/`, `.cursor/`, and docs; `/dotnet-init` restored to shorthand-guide tables

### Changed
- **FluentAssertions removed kit-wide** — `.Should()` examples in rules and skills replaced with xUnit built-in `Assert` (FA v8+ is commercial); new Assertions stance + Object Mapping (Mapperly over commercial AutoMapper) sections in `knowledge/package-recommendations.md`
- **Knowledge docs verified against NuGet/Microsoft Learn on 2026-07-22** — Wolverine 3.x → 6.x (with migration note), Aspire rewritten (correct `Aspire.Hosting.AppHost` package, v13, polyglot rebrand, aspire CLI), MediatR 14 + Lucky Penny licensing, MassTransit v9 released (v8 EOL end 2026), xunit.v3 3.x, Scrutor 7.x, Refit 13.x, WireMock.Net 2.x, StackExchange.Redis 3.x
- **Rules trimmed to exactly 600 lines** (was 669) by removing tables that duplicated their own DO/DON'T content
- **Three oversized pipeline skills converted to workflow format** (de-sloppify 277→116, health-check 320→112, security-scan 381→121) with deep content moved to `references/`
- **`disable-model-invocation: true`** on `/checkpoint` and `/wrap-up` (session-control commands are explicit-invocation only)
- `.mcp.json` declares explicit `type: "stdio"`; docs/SPEC.md and skill-benchmark-report.md stamped as historical snapshots
- Plugin version bumped to 0.11.0 (47 skills, 16 slash commands, 20 MCP tools)

## [0.10.0] — 2026-06-12

### Added
- **`/spec` — relentless specification workflow** — Turns a vague feature idea into an agreed, persisted spec before any planning or code. Structured questioning in 3–5-question rounds across nine dimensions (problem/users, scope, domain/data, API contract, authorization, edge cases, non-functionals, integrations, acceptance criteria) with a hard never-assume rule: every gap becomes a question, "I don't know" becomes an explicit deferred decision, and contradictions are challenged on the spot. Specs live at `docs/specs/<NNN>-<slug>.md` with a Draft → In Review → Approved lifecycle — approval is an explicit act, requires zero open questions, and implementation never starts from a Draft. Acceptance criteria feed `/plan` (steps), `/tdd` (first failing tests), and commit messages
- **`/plan` consumes specs** — Step 1 now checks `docs/specs/` for an approved spec as the source of truth, and recommends `/spec` before planning any feature too big to describe in one sentence

### Changed
- Plugin version bumped to 0.10.0 (45 skills, 14 slash commands)

## [0.9.0] — 2026-06-12

### Changed
- **Skill catalog consolidated: 60 → 44 skills** — Sixteen redundant skills merged or retired to cut the always-loaded description overhead (~25%) and eliminate routing collisions between overlapping skills. Surviving descriptions absorb the absorbed skills' trigger phrases, so all existing invocation phrases still route correctly:
  - **Workflow/knowledge twins merged** — each workflow now carries its methodology inline: `code-review` ← code-review-workflow + 80-20-review (blast-radius prioritization built in), `verify` ← verification-loop, `scaffold` ← scaffolding (per-architecture templates moved to `skills/scaffold/references/architecture-patterns.md`, loaded on demand), `migrate` ← migration-workflow (now also covers .NET version upgrades and NuGet updates), `build-fix` ← autonomous-loops (loop discipline: bounded iterations, progress detection, fail-safes; test-fix loop is a first-class variant), `wrap-up` ← wrap-up-ritual + session-management (owns the full handoff lifecycle including session start), `checkpoint` ← session-management's mid-session save
  - **Learning skills unified** — `instinct-system` absorbs instinct-status/export/import (now modes: "show instincts", "export instincts", "import instincts"), self-correction-loop (corrections = confirmed instincts at full confidence → MEMORY.md), and learning-log (discoveries → .claude/learning-log.md)
  - **`workflow-mastery` absorbs context-discipline** — token budget management and MCP-first navigation are now its Context Discipline section
  - **Retired** — `model-selection` (the always-loaded `.claude/rules/agents.md` already carries model guidance) and `split-memory` (native Claude Code memory supersedes it)
- **Slash commands: 16 → 13** — `/instinct-status`, `/instinct-export`, `/instinct-import` replaced by instinct-system modes; all other commands unchanged
- **New structural rule: one skill per concern** — CLAUDE.md and CONTRIBUTING.md now prohibit workflow/knowledge twin pairs and document the `references/` progressive-disclosure pattern for deep content
- **Cross-references updated everywhere** — AGENTS.md routing tables, README catalog and counts, docs/shorthand-guide.md, docs/longform-guide.md, .codex/AGENTS.md, all 5 templates, and 4 agent skill maps point at the surviving skills
- Plugin version bumped to 0.9.0

## [0.8.0] — 2026-06-11

### Added
- **YAML frontmatter on all 10 agents** — `name` + trigger-rich `description` per the current Claude Code subagent standard, so Claude can route delegation intelligently (previously agents surfaced with a generic fallback description). `build-error-resolver` and `refactor-cleaner` declare `model: sonnet` via frontmatter
- **`hooks/README.md`** — Documents which scripts are Claude Code hooks (auto-run via `hooks.json`), which are git pre-commit hooks (manual install), and which are workflow utilities
- **Fable 5 guidance** — `model-selection` skill and rules now cover the Fable tier (above Opus) for highest-stakes architecture, debugging escalation, and critical reviews

### Changed
- **Commands migrated to skills (`commands/` removed)** — Claude Code merged slash commands into skills, so all 16 commands now live at `skills/<name>/SKILL.md` (60 skills total). 13 moved as-is with `name` frontmatter added; 3 that duplicated existing skill names (`de-sloppify`, `health-check`, `security-scan`) were merged into those skills — this also fixes their double `/name` registration. All 16 slash invocations are unchanged. CI workflow, CLAUDE.md, CONTRIBUTING.md, README, and docs updated accordingly
- **CI now enforces agent frontmatter** — validate.yml checks `name`/`description` on every agent; the obsolete validate-commands job was removed
- **`model-selection` skill modernized** — Opus 4.6 references updated to the current lineup (Fable 5, Opus 4.8, Sonnet 4.6, Haiku 4.5); prose now uses tier aliases (`fable`/`opus`/`sonnet`/`haiku`) so guidance doesn't rot; added "Hardcoding Model Versions" anti-pattern
- **CLAUDE.md / CONTRIBUTING.md** — Orchestrators are authored as skills (Claude Code merged slash commands into skills); agent frontmatter schema and workflow-skill structure documented
- **README and docs** — Hooks tables now correctly distinguish Claude Code hooks from git hooks and utility scripts
- **`.claude/rules/hooks.md`** — Post-test analysis guidance now reflects how `post-test-analyze.sh` is actually invoked (piped, not automatic)
- **`plugin.json`** — Added `displayName`; description no longer claims 7 automatic hooks

### Fixed
- **`migration-workflow` skill recommended a nonexistent `--dry-run` flag** — `dotnet ef database update -- --dry-run` passes the flag to the app host and applies the migration anyway; the skill now previews SQL with `dotnet ef migrations script --idempotent`
- **`ci-cd` skill pinned GitHub Actions `@v4`** — examples updated to `@v5` (checkout, setup-dotnet, upload-artifact), matching the repo's own CI
- **Skill routing collisions** — workflow/knowledge pairs shared trigger phrases ("verify", "wrap up", "code review", "scaffold", "migration"), so Claude couldn't reliably pick the right skill; knowledge-skill descriptions (verification-loop, wrap-up-ritual, code-review-workflow, scaffolding, migration-workflow, 80-20-review, session-management, logging, checkpoint) now state the methodology they own, point action phrases at their workflow, and keep only unique triggers
- **Skill content polish from the full-portfolio audit** — serilog (correct `Elastic.Serilog.Sinks` example, `[LoggerMessage]` pattern, `Serilog.Expressions` package note), ddd (`IDomainEvent : INotification` clarified as the MIT Mediator package), project-structure (illustrative-version caveat on `Directory.Packages.props`), README count drift (skills anchor, hooks claim)
- **MCP server logged to stdout, corrupting the JSON-RPC stream** (#10) — `CWM.RoslynNavigator` now routes all console logging to stderr (`LogToStandardErrorThreshold = Trace`), as required by the MCP stdio transport spec. Previously, log lines interleaved with protocol frames caused Claude Code to drop the connection with "JSON Parse error"
- **MCP server failed with "No .NET SDKs were found" on macOS/Linux** (#9) — When `MSBuildLocator.RegisterDefaults()` cannot resolve the SDK (wrapper-script `dotnet` on PATH, e.g. Homebrew, with `DOTNET_ROOT` unset), the server now falls back to locating the SDK via `dotnet --list-sdks`. Install docs also document setting `DOTNET_ROOT` explicitly
- **`pre-bash-guard.sh` destructive-command guard was inert** — It read the command from the legacy `CLAUDE_TOOL_INPUT` env var only; it now parses the PreToolUse JSON payload from stdin (jq with grep fallback), with the env var kept as fallback

## [0.7.0] — 2026-03-22

### Added
- **Common infrastructure knowledge doc** — `knowledge/common-infrastructure.md` with copy-paste implementations for Result, ValidationFilter, GlobalExceptionHandler (IExceptionHandler), IEndpointGroup + MapEndpoints, PaginationQuery, PagedList, and Program.cs setup checklist
- **MediatR → Mediator migration guide** — `knowledge/mediatr-to-mediator-migration.md` with side-by-side API comparison, key differences (ValueTask, MessageHandlerDelegate), code examples, and step-by-step migration checklist
- **Rate limiting section** in resilience skill — fixed window, sliding window, token bucket algorithms with custom 429 ProblemDetails response and per-endpoint `.RequireRateLimiting()` usage
- **Additional `field` keyword examples** in modern-csharp skill — lazy initialization (`field ??=`) and INotifyPropertyChanged change notification patterns
- **`maxResults` parameter on `find_references`** — Caps results at 100 (default) to prevent token-blowing responses for widely-used symbols

### Changed
- **Messaging skill rewritten Wolverine-first** — All patterns (setup, publishing, consuming, outbox, saga) now show Wolverine code. MassTransit condensed to ~30-line alternative section with commercial license note
- **Modular monolith template** updated to Wolverine types — `IPublishEndpoint` → `IMessageBus`, `IConsumer<T>` → convention-based handler
- **Error-handling skill** — Global Exception Handler section now references `common-infrastructure.md` for the modern `IExceptionHandler` approach
- **MCP server performance optimizations:**
  - `find_references` — Caches `SourceText` per document (200 async calls → ~10 for multi-reference files)
  - `find_dead_code` — Fast name-based pre-filter skips ~80-90% of expensive `FindReferencesAsync` calls
  - `get_dependency_graph` — O(1) file-to-project lookup via pre-built dictionary (was O(P*D) per recursion step)
  - `detect_circular_dependencies` — Extracted `IsUserType()` helper to reduce `ToDisplayString()` allocations
  - `SymbolResolver` — Uses `SymbolEqualityComparer.Default` for dedup instead of string allocation
  - Compilation warming now runs in parallel (`Parallel.ForEachAsync`, max 4 concurrent) for ~2-4x faster startup
  - Consolidated 4 duplicate `MakeRelativePath` methods into shared `SymbolResolver.MakeRelativePath`
- Plugin version bumped to 0.7.0

## [0.6.0] — 2026-02-28

### Added
- **16 commands** — Comprehensive command library for common .NET workflows
- **10 rules** — Always-loaded rules for coding style, architecture, error handling, security, testing, performance, git workflow, hooks, packages, and agents
- **`dotnet-init` command** — Renamed from `init` for clarity

### Changed
- Rules moved to `.claude/rules/` for plugin compatibility
- Plugin manifests updated with repository URL and enhanced validation
- CI validation updated for minimal plugin.json schema
- Plugin version bumped to 0.6.0

## [0.5.0] — 2026-02-25

### Added
- **7 meta skills** — workflow-mastery, self-correction-loop, wrap-up-ritual, context-discipline, de-sloppify, convention-learner, code-review-workflow
- **NuGet publishing** — MCP server packaged as `CWM.RoslynNavigator` global tool
- **Recursive solution discovery** — BFS search up to 3 levels for .slnx/.sln files

### Changed
- MCP server project restructured to use solution file
- IEndpointGroup auto-discovery pattern enforced across all templates
- Result pattern enforced in all scaffold and VSA examples
- Scaffolding gaps fixed: validation, CancellationToken, OpenAPI, pagination
- Packages rule added to enforce latest stable NuGet versions
- README updated with IEndpointGroup, Result pattern, and scaffold checklist
- Plugin version bumped to 0.5.0

## [0.4.0] — 2026-02-21

### Added
- **Scaffolding skill** — `scaffolding` skill with complete code generation patterns for all 4 architectures (VSA, Clean Architecture, DDD, Modular Monolith). Generates features, entities, tests, and modules.
- **Project Setup skill** — `project-setup` skill with interactive workflows for project initialization (CLAUDE.md generation), codebase health checks (graded report cards), and .NET version migration guidance.
- **Code Review Workflow skill** — `code-review-workflow` skill with structured MCP-driven PR reviews: full review, quick review, and architecture compliance check patterns.
- **Migration Workflow skill** — `migration-workflow` skill with safe workflows for EF Core migrations, NuGet dependency updates, and .NET version upgrades. Includes rollback strategies.
- **Convention Learner skill** — `convention-learner` skill that detects project-specific coding conventions (naming, structure, modifiers) and enforces them in new code and reviews.
- **4 new MCP tools:**
  - `find_dead_code` — Find unused types, methods, and properties across the solution
  - `detect_circular_dependencies` — Detect project-level and type-level circular dependencies
  - `get_dependency_graph` — Visualize method call chains with configurable depth
  - `get_test_coverage_map` — Heuristic test coverage mapping by naming convention
- **4 new hooks:**
  - `post-edit-format.sh` — Auto-format C# files after edits
  - `pre-commit-antipattern.sh` — Detect anti-patterns in staged files before commit
  - `post-test-analyze.sh` — Parse test results and output actionable summary
  - `pre-build-validate.sh` — Validate project structure before build
- **7 new test files** for MCP tools: FindCallers, FindOverrides, GetSymbolDetail, FindDeadCode, DetectCircularDependencies, GetDependencyGraph, GetTestCoverageMap
- **Test data** — UnusedHelper class and OrderServiceTests class in SampleSolution for new tool tests

### Changed
- `dotnet-architect` agent now loads `scaffolding` and `project-setup` skills
- `code-reviewer` agent now loads `code-review-workflow` and `convention-learner` skills
- `ef-core-specialist` agent now loads `migration-workflow` skill
- AGENTS.md routing table expanded with 7 new intent patterns
- AGENTS.md MCP tool preferences table expanded with 4 new tools
- Skills count: 22 → 27
- MCP tools count: 11 → 15
- Hooks count: 2 → 6
- README.md rewritten with "What Makes This 10x" section and updated tables
- Plugin version bumped to 0.4.0

## [0.3.0] — 2026-02-21

### Added
- **Multi-architecture support** — New skills: `architecture-advisor`, `clean-architecture`, `ddd`
- **Workflow mastery skill** — `workflow-mastery` skill covering parallel worktrees, plan mode strategy, verification loops, auto-format hooks, permission setup, and subagent patterns for .NET (inspired by Boris Cherny's tips)
- **Workflow Standards section** in root CLAUDE.md and all 5 templates — plan before building, verify before done, fix bugs autonomously, demand elegance, use subagents, learn from corrections
- **Architecture advisor questionnaire** — 15+ questions across 6 categories to recommend the best-fit architecture (VSA, Clean Architecture, DDD + CA, Modular Monolith)
- **ADR-005** — Multi-architecture decision record superseding ADR-001 (VSA-only default)
- **Plugin distribution** — `.claude-plugin/plugin.json` and `marketplace.json` for Claude Code plugin marketplace
- **Progressive skill loading** — All 20 skill descriptions enriched with trigger keywords for better contextual loading
- **Installation section** in README with plugin marketplace commands

### Changed
- Philosophy updated from "opinionated over encyclopedic" to "guided over prescriptive"
- Architecture default changed from VSA-only to advisor-driven (supports 4 architectures)
- `dotnet-architect` agent now loads `architecture-advisor` first, then conditionally loads architecture-specific skills
- `code-reviewer` agent contextually loads `clean-architecture` and `ddd` for project structure reviews
- All 5 templates updated to reference `architecture-advisor` skill
- `web-api` template now shows 3 architecture options (VSA, CA, DDD)
- `modular-monolith` template updated to support per-module architecture choice
- Skills count: 17 → 21
- Branding: "opinionated" → "definitive"
- ADR-001 marked as superseded by ADR-005
- MediatR description updated to mention architecture-agnostic compatibility

## [Unreleased]

### Added
- Initial repository structure
- Project spec in `docs/dotnet-claude-kit-SPEC.md`
