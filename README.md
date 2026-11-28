<p align="center">
  <h1 align="center">dotnet-agent-kit</h1>
  <p align="center">
    <strong>Make Claude Code and other AI coding agents expert .NET developers.</strong>
    <br />
    53 skills &bull; 11 specialist agents &bull; 17 slash commands &bull; 10 rules &bull; 7 project templates &bull; 24 MCP tools &bull; automation hooks
    <br />
    Built for .NET 10 / C# 14. Architecture-aware. Token-efficient.
  </p>
</p>

<p align="center">
  <a href="https://codewithmukesh.com/blog/dotnet-agent-kit-guide/">
    <img src="https://img.shields.io/badge/%F0%9F%93%96%20Read%20the%20Complete%20Guide-codewithmukesh.com-512BD4?style=for-the-badge&logoColor=white" alt="Read the complete dotnet-agent-kit guide" />
  </a>
</p>

<p align="center">
  <a href="https://codewithmukesh.com/blog/dotnet-agent-kit-guide/"><strong>📖 Full Guide</strong></a> &bull;
  <a href="#installation">Installation</a> &bull;
  <a href="#per-project-setup">Quick Start</a> &bull;
  <a href="#what-makes-this-10x">10x Features</a> &bull;
  <a href="#slash-commands-17">Commands</a> &bull;
  <a href="#knowledge-skills-36">Skills</a> &bull;
  <a href="#agents-11">Agents</a> &bull;
  <a href="#rules-10">Rules</a> &bull;
  <a href="#templates-7">Templates</a> &bull;
  <a href="#roslyn-mcp-server">MCP Server</a> &bull;
  <a href="#contributing">Contributing</a>
</p>

---

> ### 📖 New here? Start with the guide
>
> **[How I Use dotnet-agent-kit: Making Claude Code Write Senior-Level .NET →](https://codewithmukesh.com/blog/dotnet-agent-kit-guide/)**
>
> The complete walkthrough: install and update the plugin, what happens in your first session, the everyday feature workflow, how the Roslyn MCP server cuts token usage, which commands keep a codebase healthy, plus FAQ and troubleshooting.
>
> *This README is the reference. The guide is how to actually use it.*

## The Problem

Claude Code is powerful, but out of the box it doesn't know **your** .NET conventions. It generates `DateTime.Now` instead of `TimeProvider`. It wraps EF Core in repository abstractions. It picks an architecture without asking about your domain. It reads entire source files when a Roslyn query would cost 10x fewer tokens.

**dotnet-agent-kit fixes all of that.**

## What This Is

A curated knowledge and action layer that sits between Claude Code and your .NET project. Install the plugin, run `/dotnet-init` once, and Claude knows:

- How to structure a business app as modular slices (modules built from vertical slices), and when VSA, Clean Architecture or DDD fit better
- How to write modern C# 14 with primary constructors, collection expressions, and records
- How to build minimal APIs with one discovered `IEndpoint` per feature, `TypedResults` unions, and ProblemDetails with stable error codes
- How to use EF Core without repository wrappers, with compiled queries and interceptors
- How to test with `WebApplicationFactory` + `Testcontainers` instead of in-memory fakes
- How to build console tools, CLIs (System.CommandLine), and desktop apps (MVVM, Avalonia, WPF), and ship them with Native AOT
- How to navigate your codebase via Roslyn semantic analysis instead of expensive file reads
- **How to scaffold complete features, run health checks, review PRs, and enforce conventions**

**One plugin install, one `/dotnet-init`, and you're set.**

## What Makes This 10x

An **action layer** on top of the knowledge layer — Claude doesn't just know the right patterns, it actively applies and enforces them:

| Capability | What It Does |
|-----------|-------------|
| **Surgical Code Analysis** | 24 Roslyn-powered MCP tools with guaranteed bounded responses. `get_symbol_source` reads ONE method body instead of the whole file. `get_file_outline` shows what's in a file before reading it. `resolve_stack_trace` turns an exception into file:line in your own code. `analyze_change_impact` answers "what breaks if I change this?" in one call. Every list-returning tool reports `Truncated` — no tool can blow your context window. In real Claude Code sessions on five open-source solutions, answers came back **32% faster** with **less than half the tool calls**, and were far more accurate (**92 vs 61** out of 100) than with the default Grep + Read ([benchmarks](#benchmarks)). |
| **Architecture Enforcement** | `/arch-check` verifies the code still matches its declared architecture (modular slices, VSA, Clean, DDD): dependency direction, layer violations, module leaks, cycles — with file:line evidence and fixes. |
| **Dependency Health** | `/outdated` reports stale packages, CVEs, and commercial-license traps (MediatR 13+, MassTransit 9+, FluentAssertions 8+, AutoMapper 15+) before an innocent update-all changes your legal position. |
| **Security Mapping** | `get_endpoint_map` inventories every route with its auth posture (`authorized`/`anonymous`/`unmarked`) in one token-cheap call — `/security-scan` starts every auth audit there. |
| **DI X-Ray** | `get_di_registrations` maps every service registration with lifetimes, duplicate detection, and captive-dependency risks (singleton holding scoped). |
| **Agents That Learn** | Specialist agents carry `memory: project` — the code reviewer, architect, and security auditor learn your conventions across sessions instead of rediscovering them. The reviewer is tool-enforced read-only; the cleanup agent works in an isolated worktree. |
| **Scaffolding** | One command → complete feature slice (endpoint, handler with a `TypedResults` union, request, validator) plus its success, permission and validation tests. Modular slices by default; VSA, Clean Architecture and DDD on request. |
| **Health Check** | Automated codebase analysis using MCP tools: anti-pattern scan, diagnostics, dead code detection, test coverage → graded report card. |
| **PR Review** | Multi-dimensional code review: anti-patterns, diagnostics, API surface changes, blast radius, architecture compliance, test coverage. |
| **Convention Learning** | Detects project-specific patterns (naming, structure, modifiers) and enforces them in new code. Adapts to your codebase. |
| **Active Hooks** | Automated quality scripts — format on edit, destructive-command guard, restore on .csproj change — tested on Windows and Linux in CI. |
| **Always Current** | Every package recommendation verified against NuGet with licensing-trap warnings, and a .NET 11 preview watch so guidance never rots. |

## Why dotnet-agent-kit?

| Metric | Without Kit | With Kit | Impact |
|--------|-------------|----------|--------|
| **Architecture decisions** | Claude picks randomly | Asks questions, recommends with rationale | Correct architecture from day one |
| **Code quality** | Generic C#, legacy patterns | Modern C# 14 with idiomatic .NET 10 | Zero "fix this pattern" revision cycles |
| **Codebase navigation** | Reads entire files (500-2000+ tokens each) | Roslyn MCP queries (30-150 tokens each) | **~10x token savings** on exploration |
| **Anti-patterns generated** | `DateTime.Now`, repository-over-EF, `new HttpClient()` | `TimeProvider`, direct DbContext, `IHttpClientFactory` | Production-ready on first generation |
| **Testing approach** | In-memory fakes, mocked everything | `WebApplicationFactory` + `Testcontainers` | Tests that catch real bugs |
| **Production resilience** | No retry, no circuit breakers | Polly v8 pipelines with telemetry | Handles transient failures automatically |

**The result**: Less time reviewing and correcting Claude's output. More time shipping features.

## Installation

> Prefer a narrated walkthrough with screenshots and troubleshooting? Read **[the complete installation and usage guide](https://codewithmukesh.com/blog/dotnet-agent-kit-guide/)**.

### Plugin Install (Recommended)

Install as a Claude Code plugin — all 53 skills (including 17 slash-command workflows), 11 agents, hooks, and MCP config activate globally. The 10 rules ship in this repo for you to copy into your project's `.claude/rules/`:

```bash
# In your terminal — install the Roslyn MCP server
dotnet tool install -g CWM.RoslynNavigator
```

> **macOS/Linux**: If the server fails with "No .NET SDKs were found", set `DOTNET_ROOT` to your .NET installation root (e.g. `/usr/local/share/dotnet`). See the [MCP server troubleshooting guide](mcp/CWM.RoslynNavigator/README.md#troubleshooting).

Then inside a Claude Code session:

```
# Add the marketplace and install the plugin
/plugin marketplace add codewithmukesh/dotnet-agent-kit
/plugin install dotnet-agent-kit
```

> **Upgrading from dotnet-claude-kit?** The kit was renamed to dotnet-agent-kit, and the plugin ID changed with it, so an install made under the old name no longer receives updates. Reinstall it once:
>
> ```
> /plugin uninstall dotnet-claude-kit@dotnet-claude-kit
> /plugin marketplace remove dotnet-claude-kit
> /plugin marketplace add codewithmukesh/dotnet-agent-kit
> /plugin install dotnet-agent-kit@dotnet-agent-kit
> ```
>
> Skills are now namespaced `dotnet-agent-kit:` (for example `/dotnet-agent-kit:verify`). The Roslyn MCP server (`CWM.RoslynNavigator`) is unchanged.

**Want your agent to pick the right skill every time?** Paste the generated [router snippet](docs/router-snippet.md) into your project's `CLAUDE.md` or `AGENTS.md`: one line telling the agent to prefer retrieval over pretraining, plus a topic-to-skill index.

**For local development/testing** (loads directly from disk, no install needed):

```bash
claude --plugin-dir /path/to/dotnet-agent-kit
```

**Using [APM](https://github.com/microsoft/apm) (Agent Package Manager)?** The repo installs as-is, with skills, agents, hooks, and the MCP server config:

```bash
apm install codewithmukesh/dotnet-agent-kit --target claude    # or --target copilot
```

Pin a tag or commit SHA (`codewithmukesh/dotnet-agent-kit#<tag-or-sha>`) to keep installs reproducible. For the Copilot target, APM renames agents to `*.agent.md` itself.

> **Windows: "Failed to finalize marketplace cache" (EPERM)?** That's a Claude Code installer issue ([anthropics/claude-code#12174](https://github.com/anthropics/claude-code/issues/12174)). Close every Claude Code session, delete `%USERPROFILE%\.claude\plugins\marketplaces\*dotnet-agent-kit*`, pause OneDrive sync if `.claude` lives under it, and run the marketplace add again.

### Per-Project Setup

Navigate to your project directory (existing or empty) and run:

```bash
/dotnet-init
```

**Existing project?** It detects your solution, scans .csproj SDKs, reads your tech stack from config, asks architecture questions, and generates a customized `CLAUDE.md`. It works for web APIs, console apps and CLI tools, desktop apps (WPF, Avalonia, WinForms, MAUI), and libraries.

**Already have a `CLAUDE.md`?** `/dotnet-init` never overwrites it silently. It asks you to **Merge** (recommended: keeps your own sections and adds or refreshes only the kit's), **Overwrite**, or **Keep**, and backs your original up to `CLAUDE.md.bak` first.

**Greenfield project?** It asks what you're building, scaffolds the full solution structure (`dotnet new sln`, projects, `Directory.Build.props`, `src/` and `tests/` folders), then generates `CLAUDE.md`. Follow up with `/scaffold` to add your first feature.

No manual template copying needed.

<details>
<summary><strong>Manual Template Copy (Alternative)</strong></summary>

If you prefer manual setup, copy the template matching your project type:

```bash
cp templates/web-api/CLAUDE.md ./CLAUDE.md           # REST API
cp templates/modular-monolith/CLAUDE.md ./CLAUDE.md   # Business app (default: modular slices)
cp templates/blazor-app/CLAUDE.md ./CLAUDE.md          # Blazor app
cp templates/worker-service/CLAUDE.md ./CLAUDE.md      # Background workers
cp templates/class-library/CLAUDE.md ./CLAUDE.md       # NuGet packages
cp templates/console-cli/CLAUDE.md ./CLAUDE.md         # Console app / CLI tool
cp templates/desktop-app/CLAUDE.md ./CLAUDE.md         # Avalonia / WPF / WinForms / MAUI
```

Replace `[ProjectName]`, update tech stack, choose your architecture.

</details>

Start Claude Code — 53 skills, 11 agents, and 24 MCP tools activate automatically. Copy the 10 rules into your project's `.claude/rules/` to make them always-loaded.

That's it. Claude now writes .NET code the way a senior .NET engineer would.

<details>
<summary><strong>Manual Install (Alternative)</strong></summary>

If you prefer to clone the repo and wire things up manually:

```bash
# 1. Install the MCP server globally
dotnet tool install -g CWM.RoslynNavigator

# 2. Register it in Claude Code at user scope (available in ALL projects)
claude mcp add --scope user cwm-roslyn-navigator -- cwm-roslyn-navigator --solution ${workspaceFolder}

# 3. Clone the kit
git clone https://github.com/codewithmukesh/dotnet-agent-kit.git

# 4. Load as a local plugin (or copy a template manually)
claude --plugin-dir ./dotnet-agent-kit
```

</details>

## What You Get

### Before dotnet-agent-kit

```csharp
// Claude generates this
public class OrderService
{
    private readonly IOrderRepository _repo;  // unnecessary abstraction over EF Core

    public async Task<Order> CreateOrder(CreateOrderDto dto)
    {
        var order = new Order();
        order.CreatedAt = DateTime.Now;  // wrong — use TimeProvider
        order.Items = dto.Items.ToList();
        await _repo.AddAsync(order);
        return order;  // leaks domain entity to API
    }
}
```

### After dotnet-agent-kit

```csharp
// Features/PlaceOrder/PlaceOrderHandler.cs: Claude generates this
internal sealed class PlaceOrderHandler(OrdersDbContext db, ICatalog catalog, TimeProvider clock) : IHandler
{
    public async Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, CancellationToken ct)
    {
        if (await catalog.FindProductAsync(request.ProductId, ct) is not { } product)
            return Problems.RuleBroken("orders.product-not-found", "The product does not exist.");

        var order = Order.Place(product, request.Quantity, clock.GetUtcNow());
        db.Orders.Add(order);
        db.Publish(new OrderPlaced(order.Id, order.Total), clock);   // outbox, same transaction
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/v1/orders/{order.Id}", OrderResponse.From(order));
    }
}
```

```csharp
// Features/PlaceOrder/PlaceOrderEndpoint.cs: discovered automatically, Program.cs never changes
internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/", HandleAsync).RequirePermission(OrdersPermissions.Manage);

    private static Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}
```

**One folder per feature. `TypedResults` unions the compiler checks and OpenAPI documents. ProblemDetails with stable error codes. Modules that talk only through contracts and an outbox. FluentValidation through one endpoint filter. TimeProvider injection. DbContext directly, no mediator, no repository.** Every pattern comes from the skills in this kit.

---

## Slash Commands (17)

Shortcut workflows that orchestrate skills and agents. Type the command and Claude handles the rest. These are workflow skills — each lives at `skills/<name>/SKILL.md`, registers its `/name` automatically, and carries its methodology inline (no separate knowledge twin to load).

| Command | Purpose | Works With |
|---------|---------|------------|
| `/dotnet-init` | Project setup (existing or greenfield) — detects or scaffolds, then generates CLAUDE.md | project-setup skill, dotnet-architect agent |
| `/spec` | Relentless questioning until human + AI agree on a persisted spec (`docs/specs/`) | feeds /plan and /tdd |
| `/plan` | Architecture-aware planning — consumes approved specs | architecture-advisor skill, dotnet-architect agent |
| `/verify` | 7-phase verification: build → analyzers → antipatterns → tests → security → format → diff | — |
| `/tdd` | Red-green-refactor with xUnit + Testcontainers | testing skill, test-engineer agent |
| `/scaffold` | Architecture-aware feature scaffolding (all 4 architectures, per-architecture templates included) | dotnet-architect agent |
| `/code-review` | MCP-powered, blast-radius-prioritized code review | code-reviewer agent |
| `/build-fix` | Bounded build-fix and test-fix loops with progress detection | build-error-resolver agent |
| `/checkpoint` | Mid-session save: commit + brief handoff note | — |
| `/security-scan` | OWASP + secrets + vulnerable dependency audit | security-auditor agent |
| `/migrate` | EF Core schema, .NET version, and NuGet migrations with rollback | ef-core-specialist agent |
| `/health-check` | Project health assessment with letter grades (A-F) | code-reviewer agent |
| `/de-sloppify` | Systematic cleanup: format → dead code → analyzers → sealed | refactor-cleaner agent |
| `/wrap-up` | Session handoff lifecycle: end-of-session ritual + session-start loading | instinct-system skill |
| `/outdated` | Dependency health: outdated packages, CVEs, and commercial-license traps | get_nuget_packages MCP tool |
| `/arch-check` | Architecture conformance: dependency direction, layer violations, module leaks | get_project_graph MCP tool |
| `/token-report` | Measured token savings, tool leaderboard, and adoption rate | Stats CLI |

Instinct operations (status, export, import) are modes of the [instinct-system](skills/instinct-system/SKILL.md) skill — say "show instincts", "export instincts", or "import instincts".

## Rules (10)

Project-level conventions that apply to every interaction once loaded. Rules ship in this repo (and via the templates) — copy them into your project's `.claude/rules/` to make them always-loaded.

| Rule | Enforces |
|------|----------|
| [coding-style](.claude/rules/coding-style.md) | C# 14 conventions, file-scoped namespaces, primary constructors, sealed, records |
| [architecture](.claude/rules/architecture.md) | Ask before recommending, no repo over EF, feature folders, dependency direction |
| [security](.claude/rules/security.md) | No hardcoded secrets, parameterized queries, explicit auth, HTTPS |
| [testing](.claude/rules/testing.md) | Integration-first, WebApplicationFactory + Testcontainers, AAA pattern |
| [performance](.claude/rules/performance.md) | CancellationToken propagation, TimeProvider, IHttpClientFactory, HybridCache |
| [error-handling](.claude/rules/error-handling.md) | TypedResults unions, ProblemDetails with stable codes, no broad catch, boundary validation |
| [git-workflow](.claude/rules/git-workflow.md) | Conventional commits, atomic commits, never force-push main |
| [agents](.claude/rules/agents.md) | MCP-first, subagent routing, skill loading order |
| [hooks](.claude/rules/hooks.md) | Auto-accept formatting, never skip pre-commit hooks |
| [packages](.claude/rules/packages.md) | Always use latest stable NuGet versions, never rely on training data versions |

## Knowledge Skills (36)

Code-heavy reference files that teach Claude .NET best practices. Each skill is under 400 lines with concrete code examples, anti-patterns (BAD/GOOD comparisons), and decision guides. (The other 17 of the 53 skills are the workflow orchestrators documented under [Slash Commands](#slash-commands-17).)

| Category | Skills | What Claude Learns |
|----------|--------|--------------------|
| **Architecture** | [architecture-advisor](skills/architecture-advisor/SKILL.md), [modular-slices](skills/modular-slices/SKILL.md), [vertical-slice](skills/vertical-slice/SKILL.md), [clean-architecture](skills/clean-architecture/SKILL.md), [ddd](skills/ddd/SKILL.md), [project-structure](skills/project-structure/SKILL.md) | Modular slices by default: modules with contracts projects, feature folders, `IEndpoint` + `IHandler`, per-module outbox, architecture tests. VSA for single-area apps, CA or DDD when the questionnaire points there. |
| **Core Language** | [modern-csharp](skills/modern-csharp/SKILL.md) | Primary constructors, collection expressions, `field` keyword, records, pattern matching, spans |
| **Web / API** | [minimal-api](skills/minimal-api/SKILL.md), [api-versioning](skills/api-versioning/SKILL.md), [authentication](skills/authentication/SKILL.md), [openapi](skills/openapi/SKILL.md), [scalar](skills/scalar/SKILL.md), [httpclient-factory](skills/httpclient-factory/SKILL.md) | `MapGroup`, `TypedResults`, endpoint filters, JWT/OIDC, Asp.Versioning, built-in OpenAPI, typed HTTP clients |
| **Data** | [ef-core](skills/ef-core/SKILL.md) | No repository wrappers. Compiled queries, interceptors, `ExecuteUpdateAsync`, value converters |
| **Resilience** | [error-handling](skills/error-handling/SKILL.md), [resilience](skills/resilience/SKILL.md), [caching](skills/caching/SKILL.md), [messaging](skills/messaging/SKILL.md) | TypedResults + ProblemDetails, Polly v8 pipelines, `HybridCache`, built-in outbox/inbox, Hangfire, broker clients |
| **Observability** | [logging](skills/logging/SKILL.md), [serilog](skills/serilog/SKILL.md), [opentelemetry](skills/opentelemetry/SKILL.md) | Health checks and correlation IDs, Serilog structured logging, OpenTelemetry traces and metrics |
| **Testing** | [testing](skills/testing/SKILL.md) | xUnit v3, `WebApplicationFactory`, `Testcontainers`, Verify snapshots |
| **DevOps** | [docker](skills/docker/SKILL.md), [container-publish](skills/container-publish/SKILL.md), [ci-cd](skills/ci-cd/SKILL.md), [aspire](skills/aspire/SKILL.md) | Multi-stage builds, Dockerfile-less SDK publishing, GitHub Actions, Aspire orchestration |
| **Console & Desktop** | [console-cli](skills/console-cli/SKILL.md), [desktop-mvvm](skills/desktop-mvvm/SKILL.md), [avalonia](skills/avalonia/SKILL.md), [native-aot](skills/native-aot/SKILL.md) | System.CommandLine 2.x, exit codes and stdout/stderr discipline, CommunityToolkit.Mvvm, Avalonia 12 compiled bindings, Native AOT and trimming |
| **Cross-cutting** | [dependency-injection](skills/dependency-injection/SKILL.md), [configuration](skills/configuration/SKILL.md) | Keyed services, Options pattern, secrets management |
| **Project Setup** | [project-setup](skills/project-setup/SKILL.md), [convention-learner](skills/convention-learner/SKILL.md) | Solution scaffolding, convention detection and enforcement |
| **Workflow & Learning** | [workflow-mastery](skills/workflow-mastery/SKILL.md), [instinct-system](skills/instinct-system/SKILL.md) | Parallel worktrees, plan mode strategy, subagent patterns, context discipline; confidence-scored instincts, correction capture, discovery logging |

## Agents (11)

Specialist agents that Claude routes queries to automatically. Each agent loads the right skills, uses MCP tools for context, and knows its boundaries.

| Agent | When It Activates | What It Does |
|-------|-------------------|-------------|
| [dotnet-architect](agents/dotnet-architect.md) | "set up project", "architecture", "scaffold feature", "init project" | Runs the architecture questionnaire, scaffolds features, initializes projects |
| [api-designer](agents/api-designer.md) | "create endpoint", "OpenAPI", "versioning" | Designs minimal API endpoints with proper metadata, versioning, and auth |
| [ef-core-specialist](agents/ef-core-specialist.md) | "database", "migration", "query", "DbContext" | Optimizes queries, configures entities, manages migrations safely |
| [test-engineer](agents/test-engineer.md) | "write tests", "test strategy", "coverage" | Integration-first testing with real databases via Testcontainers |
| [security-auditor](agents/security-auditor.md) | "security", "authentication", "JWT" | OWASP top 10, auth configuration, secrets management |
| [performance-analyst](agents/performance-analyst.md) | "performance", "benchmark", "caching" | Identifies hot paths, configures HybridCache, async optimization |
| [devops-engineer](agents/devops-engineer.md) | "Docker", "CI/CD", "Aspire", "deploy" | Multi-stage Dockerfiles, GitHub Actions pipelines, Aspire orchestration |
| [code-reviewer](agents/code-reviewer.md) | "review this code", "PR review", "health check", "conventions" | MCP-driven multi-dimensional review, convention detection and enforcement |
| [build-error-resolver](agents/build-error-resolver.md) | "fix build", "build errors", "won't compile" | Autonomous build-fix loop: parse errors → categorize → fix → rebuild |
| [refactor-cleaner](agents/refactor-cleaner.md) | "clean up", "dead code", "de-sloppify" | Systematic cleanup: dead code removal, formatting, sealing, CancellationToken |
| [app-engineer](agents/app-engineer.md) | "CLI", "console app", "dotnet tool", "desktop", "WPF", "Avalonia", "MVVM", "Native AOT" | Command trees and exit codes, MVVM view models, Avalonia controls, AOT/trimmed publishing |

## Templates (7)

Drop-in `CLAUDE.md` files that configure Claude for specific project types. Copy one file, replace the placeholders, done.

| Template | For | Includes |
|----------|-----|----------|
| [web-api](templates/web-api/) | Single-area REST APIs, microservices | Feature slices with `IEndpoint` + `IHandler`, TypedResults, EF Core, testing |
| [modular-monolith](templates/modular-monolith/) | Business apps (the default) | Modular slices: contracts projects, per-module schema, outbox/inbox events, Api/Worker/Migrator hosts, architecture tests |
| [blazor-app](templates/blazor-app/) | Blazor Server / WASM / Auto | Component organization, render mode strategy, bUnit testing |
| [worker-service](templates/worker-service/) | Background processing | BackgroundService patterns, Hangfire, broker consumers, proper cancellation |
| [class-library](templates/class-library/) | NuGet packages, shared libraries | Public API design, XML docs, semantic versioning, SourceLink |
| [console-cli](templates/console-cli/) | Console apps, CLI tools, dotnet tools | System.CommandLine 2.x, exit codes, stdio discipline, tool packaging, Native AOT |
| [desktop-app](templates/desktop-app/) | Avalonia, WPF, WinForms, MAUI | MVVM with CommunityToolkit.Mvvm, Generic Host, UI threading, per-OS publishing |

## Roslyn MCP Server

Token-efficient codebase navigation via Roslyn semantic analysis. Instead of Claude reading entire source files (500-2000+ tokens each), it queries the MCP server for exactly what it needs (30-150 tokens).

| Tool | What It Does | Replaces |
|------|-------------|----------|
| `find_symbol` | Locate type/method definitions | Grep/Glob across all .cs files |
| `find_references` | Find all usages of a symbol | Grep for the type name |
| `find_implementations` | Find interface implementors | Searching for `: IInterface` |
| `find_callers` | Find all methods calling a method | Manual grep for method name |
| `find_overrides` | Find overrides of virtual/abstract methods | Searching for `override` keyword |
| `get_type_hierarchy` | Inheritance chain + interfaces | Reading multiple files |
| `get_project_graph` | Solution dependency tree | Parsing .csproj files manually |
| `get_public_api` | Public API without full file | Reading entire source files |
| `get_symbol_detail` | Full signature, params, declared type, XML docs, by name, SymbolId, or file position | Reading entire source files, or the file around a line number |
| `get_diagnostics` | Compiler warnings/errors | Running `dotnet build` and parsing |
| `detect_antipatterns` | 10 .NET anti-pattern rules | Manual code review |
| `find_dead_code` | Unused types, methods, properties | Manual inspection of all files |
| `detect_circular_dependencies` | Project and type-level cycles | Manually tracing references |
| `get_dependency_graph` | Method call chain visualization | Reading multiple files and tracing |
| `get_test_coverage_map` | Heuristic test coverage mapping | Searching for test files manually |
| `get_symbol_source` | Exact source of ONE member (bounded, capped) | Reading the whole file for one method |
| `get_file_outline` | Type/member skeleton of a file, no bodies | Reading the file to see what's in it |
| `get_nuget_packages` | PackageReference inventory with CPM awareness | Parsing csproj/props files manually |
| `get_endpoint_map` | Route inventory with auth posture per endpoint | Grepping Map*/controllers by hand |
| `get_di_registrations` | DI map: lifetimes, duplicates, captive risks (MS.DI, Prism, Autofac) | Reading Program.cs and extensions |
| `resolve_stack_trace` | Maps an exception's frames to file:line in your own code | Reading the trace and hunting for each method |
| `analyze_change_impact` | "What breaks if I change this?" — callers, implementers, affected tests | Chaining several reference searches |
| `preview_rename` | What a semantic rename would change, without writing anything | Grepping the name and guessing which hits are real |
| `get_workspace_status` | What is loaded, warm-up progress, and any project that loaded incompletely | Wondering why a search came back empty |

Once the `CWM.RoslynNavigator` global tool is installed, the plugin's `.mcp.json` starts the server automatically. The server loads analyzers from shadow copies, so it never locks files in `~/.nuget/packages` or blocks `dotnet restore`.

See [mcp/CWM.RoslynNavigator/README.md](mcp/CWM.RoslynNavigator/README.md) for details.

### Benchmarks

We measured the navigator on five open-source .NET solutions, from a 9-project template to a 270-project framework, in two ways. First, real Claude Code sessions answering the same questions with and without the navigator. Second, the published 0.8.0 against the current build. Everything ran on one machine (Windows, 24 threads, .NET SDK 10.0.403) on 2026-11-04.

#### Real Claude Code sessions: with vs without the navigator

Without the navigator, Claude Code answers a code question with its built-in Grep, Glob and Read tools, and most AI coding agents work the same way. We asked Claude Code (Sonnet 5.5) 11 everyday questions on each solution, such as "Which methods call `AbpModule.IsAbpModule`?", "Which classes implement `IShape`?" and "Map this stack trace to the source". Each question ran as a fresh headless session, once with only the default tools and once with the navigator added. Time runs from asking to the final answer and includes every model round trip. A separate, blinded judge session then scored each answer from 0 to 100 for correctness and completeness.

| Size | Solution | Projects | Time for 11 questions | Accuracy (0–100) | Tool calls | Cost |
|---|---|---:|---:|---:|---:|---:|
| Small | [CleanArchitecture](https://github.com/ardalis/CleanArchitecture) | 9 | 112 s → **62 s** | 59 → **95** | 23 → **16** | $0.34 → **$0.20** |
| Small | [eShop](https://github.com/dotnet/eShop) | 28 | 90 s → **64 s** | 78 → **95** | 17 → **11** | $0.26 → **$0.25** |
| Medium | [Jellyfin](https://github.com/jellyfin/jellyfin) | 41 | 168 s → **127 s** | 70 → **93** | 27 → **11** | $0.69 → **$0.44** |
| Large | [OrchardCore](https://github.com/OrchardCMS/OrchardCore) | 257 | 179 s → **133 s** | 48 → **91** | 35 → **11** | $0.53 → $0.55 |
| XL | [ABP Framework](https://github.com/abpframework/abp) | 270 | 186 s → **116 s** | 49 → **86** | 35 → **13** | $0.55 → $0.63 |
| | **All 55 questions** | | **734 s → 502 s (−32%)** | **61 → 92** | **137 → 62** | **$2.37 → $2.08 (−12%)** |

With the navigator, Claude answered faster on 48 of the 55 questions and more accurately on 53. The median question took 7.6 s instead of 11.9 s, 52 answers scored 80 or more (17 without it), and on the two largest solutions it needed about a third of the tool calls. Speed is the smaller part of the story. Without the navigator, Claude answers from Grep's matching lines instead of opening every file, which is quick but often wrong:

| Question | Without the navigator | With the navigator |
|---|---|---|
| Which methods call `BaseItem.GetParent`? (Jellyfin) | 33.3 s, 6 tool calls, accuracy 40 | 9.2 s, 1 tool call, accuracy 100 |
| Which methods call `AbpModule.IsAbpModule`? (ABP) | 13.5 s, 4 tool calls, accuracy 40 | 9.9 s, 1 tool call, accuracy 100 |
| Show the type hierarchy of `AbpModule` (ABP) | 15.7 s, 6 tool calls, accuracy 30 | 12.0 s, 1 tool call, accuracy 88 |
| Show the type hierarchy of `StartupBase` (OrchardCore) | 20.9 s, 6 tool calls, accuracy 60 | 10.0 s, 1 tool call, accuracy 88 |

A few honest notes:

- **The cost saving is smaller on the largest solutions.** The navigator now returns complete answers (all 525 usages of an interface, all 317 derived types) where it used to stop at 50–100, and those answers are bigger. OrchardCore and ABP cost slightly more with the navigator; the three smaller solutions cost less.
- **It is not faster on every question.** 7 of the 55 were slower, mostly ones that returned a very large list.
- **It's one session per question per arm.** Model runs vary, so trust the totals more than any single row.
- **The judge is a model, not a human reviewer.** It is blinded to which arm wrote which answer. It checks each answer against the navigator's compiler-backed output and is told not to penalise correct items missing from it.
- **Both arms ran without Bash**, so neither could run `rg` or `dotnet build`.
- **Navigator startup isn't in these times.** It is in the next table.

#### Before vs after: the published 0.8.0 vs the current build

"Ready" is the time from server start until it answers instead of saying "loading". The first start on a machine runs the full MSBuild load. After that, the load is restored from a persistent cache and checked in the background, so OrchardCore and ABP are ready in about 3 seconds instead of 45–100.

| Solution | Ready (before → after) | Ready, second start (load cache) | `find_dead_code` | `get_test_coverage_map` | `detect_antipatterns` |
|---|---:|---:|---:|---:|---:|
| CleanArchitecture | 7.6 s → **3.2 s** | **1.3 s** | 0.49 s → **0.08 s** | 0.89 s → **0.02 s** | 0.31 s → **0.12 s** |
| eShop | 8.5 s → **4.5 s** | **1.4 s** | 1.3 s → **0.16 s** | 4.6 s → **0.05 s** | 0.62 s → **0.23 s** |
| Jellyfin | 12.7 s → **8.5 s** | **1.7–2.2 s** | 13.7 s → **1.0 s** | 16.0 s → **0.16 s** | 2.8 s → **2.4 s** |
| OrchardCore | 93.5 s → **44.4 s** | **2.8–3.6 s** | 25.1 s → **0.9 s** | 11.4 s → **0.18 s** | 50.0 s → **0.3 s** |
| ABP Framework | 77.2 s → **47.2 s** | **2.4–2.5 s** | 15.5 s → **0.9 s** | 12.6 s → **0.26 s** | 4.9 s → **0.39 s** |

Tool times are the first call after warm-up, so they include any compilation the tool needs. After that, navigation calls such as `find_symbol`, `get_symbol_source` and `get_type_hierarchy` answer in 1–10 ms at every size, and `analyze_change_impact` (new since 0.8.0) answers in about 1 s on OrchardCore, down from 54 s in an earlier build.

A few honest notes:

- Some first calls are no faster than 0.8.0. On OrchardCore, the first `find_references` and `find_callers` take 1.6–1.8 s against 1.0–1.2 s, because those searches now cover interface and base-class callers.
- Faster loading on eShop and ABP comes from loading through several MSBuild processes at once, which uses more memory while it runs (ABP peaked at 4.5 GB). Use `--load-parallelism 1` if memory matters more than startup time.

Full results: [the A/B report](mcp/CWM.RoslynNavigator/bench/results/2026-11-04-ab-v2/report.md) has every question, answer, score and token count. [The server benchmark](mcp/CWM.RoslynNavigator/bench/results/2026-11-04-final/report.md) has per-tool latency, memory, and response sizes. To run either yourself, see [the A/B harness](mcp/CWM.RoslynNavigator/bench/ab/README.md) and [the benchmark harness](mcp/CWM.RoslynNavigator/bench/README.md).

## Knowledge Base

Living reference documents updated per .NET release:

| Document | Purpose |
|----------|---------|
| [dotnet-whats-new](knowledge/dotnet-whats-new.md) | .NET 10 / C# 14 features and how to use them |
| [common-antipatterns](knowledge/common-antipatterns.md) | Patterns Claude should never generate |
| [package-recommendations](knowledge/package-recommendations.md) | Vetted NuGet packages with rationale and "when NOT to use" |
| [breaking-changes](knowledge/breaking-changes.md) | .NET migration gotchas |
| [common-infrastructure](knowledge/common-infrastructure.md) | Copy-paste implementations: Problems, validation filter, IExceptionHandler, IEndpoint discovery, pagination |
| [mediatr-to-mediator-migration](knowledge/mediatr-to-mediator-migration.md) | Step-by-step MediatR → Mediator (MIT, source-generated) migration guide |
| [decisions/](knowledge/decisions/) | Architecture Decision Records explaining every default |

## Hooks & Automation Scripts (8)

Four Claude Code hooks run automatically (declared in `hooks/hooks.json`); the rest are git pre-commit hooks and workflow utilities — see [hooks/README.md](hooks/README.md) for setup:

| Script | Kind | What It Does |
|------|-------|-------------|
| `pre-bash-guard.sh` | Claude Code hook — PreToolUse (Bash) | Parses each command and blocks destructive ones (force push, `reset --hard`, `clean -f`, `rm -rf` outside build output) plus machine-wide ones (`pkill`, `dotnet build-server shutdown`, deleting NuGet caches). A command that only *mentions* one, like a grep pattern or a commit message, passes ([ADR-007](knowledge/decisions/007-command-word-guard.md)) |
| `post-edit-format.sh` | Claude Code hook — PostToolUse (*.cs) | Auto-formats C# files after edits with `dotnet format`, or CSharpier when the repo uses it, and prints the error if formatting fails (`CWM_POST_EDIT_FORMAT=off` disables it) |
| `post-scaffold-restore.sh` | Claude Code hook — PostToolUse (*.csproj) | `dotnet restore` after project file changes |
| `post-edit-slop-guard.sh` | Claude Code hook — PostToolUse (*.cs) | Blocks shortcuts that make a build or test pass without fixing it, in the lines an edit adds: `#pragma warning disable` with no reason, `[Fact(Skip...)]`, `Assert.True(true)`, empty `catch { }`, `NotImplementedException` stubs. Old violations never block (`CWM_SLOP_GUARD=warn` reports only, `=off` disables it) |
| `pre-commit-format.sh` | Git pre-commit (manual install) | `dotnet format --verify-no-changes` ensures consistent formatting |
| `pre-commit-antipattern.sh` | Git pre-commit (manual install) | Detects `async void`, sync-over-async, `new HttpClient()`, and `DateTime.Now` in the lines a commit adds ([why text, not an analyzer](knowledge/decisions/006-three-tier-antipattern-detection.md)) |
| `post-test-analyze.sh` | Utility (pipe test output) | Parses test results and outputs actionable summary |
| `pre-build-validate.sh` | Utility (run before builds) | Validates project structure (solution file, Directory.Build.props, test projects) |

## Defaults & Decisions

Every default is documented with an ADR explaining **why**:

| Decision | Default | Why |
|----------|---------|-----|
| Architecture | Modular slices | Modules built from vertical slices; the advisor still picks VSA, CA or DDD when they fit better ([ADR-008](knowledge/decisions/008-modular-slices-default.md)) |
| Error handling | TypedResults unions + ProblemDetails | Compile-checked responses, stable error codes, `Result<T>` only for non-HTTP code ([ADR-008](knowledge/decisions/008-modular-slices-default.md)) |
| ORM | EF Core | Best developer experience for most scenarios ([ADR-003](knowledge/decisions/003-ef-core-default-orm.md)) |
| Caching | HybridCache | Built-in stampede protection, L1+L2 ([ADR-004](knowledge/decisions/004-hybrid-cache-default.md)) |
| APIs | Minimal APIs | Lighter, composable, architecture-agnostic |
| Testing | Integration-first | `WebApplicationFactory` + `Testcontainers` over in-memory fakes |
| Time | `TimeProvider` | Testable, injectable, no more `DateTime.Now` |
| HTTP clients | `IHttpClientFactory` | No more `new HttpClient()` socket exhaustion |

## Repository Structure

```
dotnet-agent-kit/
├── CLAUDE.md                    # Instructions for developing THIS repo
├── AGENTS.md                    # Agent routing & orchestration
├── agents/                      # 11 specialist agents
├── skills/                      # 53 skills (incl. 17 slash-command workflows)
├── .claude/rules/               # 10 always-loaded rules
├── templates/                   # 7 drop-in CLAUDE.md templates
├── knowledge/                   # Living reference documents + ADRs
├── mcp/CWM.RoslynNavigator/     # Roslyn MCP server (24 tools)
├── mcp-configs/                 # MCP server config templates
├── hooks/                       # Claude Code hooks + git hooks + utilities
├── docs/                        # Shorthand + longform guides
├── .mcp.json                    # MCP server registration
├── .claude-plugin/              # Plugin marketplace manifests
├── .cursor/rules/               # Cursor IDE compatibility
├── .codex/                      # Codex CLI compatibility
├── opencode.json                # OpenCode config (MCP + rules)
├── .opencode/                   # OpenCode compatibility
├── .kimi-plugin/                # Kimi Code plugin manifest
└── .github/workflows/           # CI validation
```

## Multi-Platform Support

dotnet-agent-kit works with multiple AI coding tools:

| Platform | Config File | What It Provides |
|----------|------------|-----------------|
| **Claude Code** | `.claude-plugin/plugin.json` | Full integration: skills, agents, commands, rules, hooks, MCP |
| **Cursor** | `.cursor/rules/dotnet-rules.md` | Consolidated .NET rules for Cursor IDE |
| **Codex CLI** | `.codex/AGENTS.md` | Agent configuration pointing to skills and agents |
| **OpenCode** | `opencode.json` + `.opencode/AGENTS.md` | Roslyn MCP server, consolidated rules, and agent/skill catalog |
| **Kimi Code** | `.kimi-plugin/plugin.json` | Skills, agents, and the Roslyn MCP server. Install with `/plugins install https://github.com/codewithmukesh/dotnet-agent-kit` |
| **APM** (Claude, Copilot, Cursor, Codex) | Repo layout as-is | `apm install codewithmukesh/dotnet-agent-kit --target <tool>` deploys skills, agents, hooks, and the MCP server |

## Documentation

| Guide | For | Content |
|-------|-----|---------|
| **[📖 How I Use dotnet-agent-kit](https://codewithmukesh.com/blog/dotnet-agent-kit-guide/)** | **Start here** | **Install, update, first session, everyday feature workflow, Roslyn MCP token savings, health commands, FAQ, troubleshooting** |
| [Shorthand Guide](docs/shorthand-guide.md) | Quick reference | All commands, skills, agents, hooks, MCP tools with cross-reference matrix |
| [Longform Guide](docs/longform-guide.md) | Deep dive | Workflows, token optimization, autonomous patterns, troubleshooting |

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for how to add skills, agents, commands, rules, knowledge, templates, and MCP tools.

## License

[MIT](LICENSE)

---

<p align="center">
  <strong>📖 Read the complete guide: <a href="https://codewithmukesh.com/blog/dotnet-agent-kit-guide/">How I Use dotnet-agent-kit</a></strong>
</p>

<p align="center">
  Built by <a href="https://codewithmukesh.com">Mukesh Murugan</a> &bull; Powered by Claude Code
</p>
