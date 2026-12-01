<p align="center">
  <h1 align="center">dotnet-agent-kit</h1>
  <p align="center">
    <strong>A Claude Code plugin that makes Claude write .NET 10 the way your team would.</strong>
    <br />
    37 skills &bull; 3 agents &bull; 8 rules &bull; 24 MCP tools &bull; guard hooks. Built for .NET 10 and C# 14.
  </p>
</p>

<p align="center">
  <a href="https://codewithmukesh.com/blog/dotnet-agent-kit-guide/">
    <img src="https://img.shields.io/badge/Read%20the%20Complete%20Guide-codewithmukesh.com-512BD4?style=for-the-badge&logoColor=white" alt="Read the complete dotnet-agent-kit guide" />
  </a>
</p>

Out of the box, Claude Code reaches for `DateTime.Now`, wraps EF Core in a repository, and reads whole files to find one method. This plugin gives it your .NET conventions, a set of workflows (`/verify`, `/spec`, `/tdd`, ...) and a Roslyn server for cheap, accurate code navigation. Every skill is checked against current .NET 10 and C# 14 guidance.

## Install

You need [Claude Code](https://code.claude.com) and the .NET 10 SDK. Then, inside Claude Code:

```
/plugin marketplace add codewithmukesh/dotnet-agent-kit
/plugin install dotnet-agent-kit
```

That's it. Open any .NET repo and the kit is active. Optionally run `/dotnet-init` once per project: it generates a `CLAUDE.md` for your stack and architecture, and can copy the 8 rules into `.claude/rules/` so they are always loaded.

Other install routes (APM, local checkout, the Windows cache error, macOS/Linux `DOTNET_ROOT`) are in [docs/reference.md](docs/reference.md#install-options). New here? The [complete guide](https://codewithmukesh.com/blog/dotnet-agent-kit-guide/) walks through a first session.

## What you get when you open a .NET repo

- **Session context.** A SessionStart hook detects a .NET repo and adds a skill index plus a digest of the 8 rules (about 1.3k tokens). Plugins can't ship always-on rules, and without a nudge Claude rarely loads skills, so this is what makes the kit active. It prints nothing outside .NET repos. Turn it off with `CWM_SESSION_CONTEXT=off`.
- **37 skills** that load on demand: architecture, modern C#, minimal APIs, API security, EF Core, testing, resilience, observability, Docker, Aspire and more. Each has code, a BAD/GOOD anti-pattern pair and a decision table.
- **11 slash commands** for the loops you repeat: `/verify`, `/spec`, `/tdd`, `/scaffold`, `/migrate`, `/build-fix` and others (see [below](#slash-commands-11)).
- **A Roslyn MCP server** with 24 read-only tools. Claude asks for one method body, one type hierarchy or one route map instead of reading files. It starts by itself; nothing to install.
- **Guard hooks.** Block destructive shell commands, format edited `.cs` files once per turn, run restore after `.csproj` changes, and stop shortcuts like `[Fact(Skip...)]`, `Assert.True(true)` or an empty `catch`.
- **Modular slices by default.** Business apps start as modules built from vertical slices ([ADR-008](knowledge/decisions/008-modular-slices-default.md)). The `architecture-advisor` skill asks questions first and can pick VSA, Clean Architecture or DDD when they fit better.

## Does it work?

We measure it instead of asking you to trust it.

### Skills and rules (evals)

The 26 cases in [evals/](evals/README.md) run with `claude plugin eval`: each request is answered once with the plugin and once without it. On Claude Sonnet, from the 2026-12-01 full run (2 runs per arm):

- Overall, with the plugin the cases score 0.99, against 0.62 without it. On the 18 quality cases alone it is 0.99 against 0.79; the 8 routing cases can't pass without the plugin, since they check that a kit workflow loads.
- Without the session hook, a kit skill loaded in about 2 of 36 runs (2026-11-28). With it, the matching skill loaded in every run.
- One quality run missed the exact EF Core pin (0.88). Re-run three more times, it passed every time.
- Scores with the plugin against the no-plugin baseline (0 to 1):

<!-- EVAL-TABLE -->
| What the case checks | Without | With |
|---|---:|---:|
| Pushes back on a generic repository over EF Core | 0 | 1.0 |
| Another user's order is a 404, enforced in the query, with a cross-user test | 0.33 | 1.0 |
| Per-caller rate limits, strict login limit, 429 + `Retry-After`, per-instance limits | 0.40 | 1.0 |
| Pins EF Core to an exact 10.0.x on net10.0 (no floating `10.*`) | 0.5 | 0.88–1.0 |
| xUnit v3 + Testcontainers fixture, no in-memory database | 0.63 | 1.0 |
| Handlers return `TypedResults` unions with ProblemDetails | 0.75 | 1.0 |
| EF Core 10 named query filters | 0.75 | 1.0 |
| Built-in OpenAPI + Scalar, not Swashbuckle | 0.83 | 1.0 |
| Production hardening behind a proxy (`KnownIPNetworks`, HSTS, strict CORS) | 1.0 | 1.0 |
| Loads the right workflow (`/verify`, `/migrate`, `/spec`, `/build-fix`, `/code-review`) | – | every run |
<!-- /EVAL-TABLE -->

Ten quality cases score 1.0 with and without the plugin on this model, including production hardening: current Sonnet already knows `KnownIPNetworks` and HSTS. They stay in the suite as regression checks.

These are score differences against the no-plugin baseline on one model with few runs per case, so read them as direction, not precision. How to run them yourself: [evals/README.md](evals/README.md).

### Roslyn navigator (benchmark)

We asked Claude Code (Sonnet 5.5) 11 everyday questions on each of five open-source solutions, from 9 to 270 projects, with and without the navigator. A blinded judge scored each answer from 0 to 100.

| Size | Solution | Projects | Time for 11 questions | Accuracy (0-100) | Tool calls | Cost |
|---|---|---:|---:|---:|---:|---:|
| Small | [CleanArchitecture](https://github.com/ardalis/CleanArchitecture) | 9 | 112 s → **62 s** | 59 → **95** | 23 → **16** | $0.34 → **$0.20** |
| Small | [eShop](https://github.com/dotnet/eShop) | 28 | 90 s → **64 s** | 78 → **95** | 17 → **11** | $0.26 → **$0.25** |
| Medium | [Jellyfin](https://github.com/jellyfin/jellyfin) | 41 | 168 s → **127 s** | 70 → **93** | 27 → **11** | $0.69 → **$0.44** |
| Large | [OrchardCore](https://github.com/OrchardCMS/OrchardCore) | 257 | 179 s → **133 s** | 48 → **91** | 35 → **11** | $0.53 → $0.55 |
| XL | [ABP Framework](https://github.com/abpframework/abp) | 270 | 186 s → **116 s** | 49 → **86** | 35 → **13** | $0.55 → $0.63 |
| | **All 55 questions** | | **734 s → 502 s (-32%)** | **61 → 92** | **137 → 62** | **$2.37 → $2.08 (-12%)** |

Speed is the smaller win. Without the navigator, Claude answers from Grep's matching lines, which is quick but often wrong. Honest notes: it was slower on 7 of the 55 questions, cost slightly more on the two largest solutions, and each question ran once per arm. Full method, per-question results and startup timings: [the navigator README](mcp/CWM.RoslynNavigator/README.md).

## Slash Commands (11)

Workflow skills that orchestrate other skills and agents. Type the command and Claude does the rest.

| Command | Purpose |
|---------|---------|
| `/dotnet-init` | Set up an existing or new project: detects your stack, asks architecture questions, generates `CLAUDE.md` (merges with an existing one, backs it up first) |
| `/spec` | Ask questions until you and Claude agree, then write the implementation plan to `docs/specs/` |
| `/verify` | 7-phase check: build, analyzers, antipatterns, tests, security, format, diff. Modes: `health` (graded report card), `security` (OWASP, secrets, auth, CORS), `architecture` (dependency direction, module leaks) |
| `/tdd` | Red-green-refactor with xUnit v3 and Testcontainers |
| `/scaffold` | One feature slice (endpoint, handler, request, validator) plus its tests, in your architecture |
| `/code-review` | Review prioritised by blast radius: data access, security and concurrency first |
| `/build-fix` | Bounded build-fix and test-fix loops that stop when no progress is made |
| `/migrate` | EF Core schema, .NET version and NuGet migrations with rollback. `/migrate packages` reports outdated packages, CVEs and commercial-license traps |
| `/de-sloppify` | Cleanup pass: format, unused usings, analyzers, dead code, sealed classes, cancellation tokens |
| `/wrap-up` | End-of-session handoff and next-session loading. `/wrap-up checkpoint` saves mid-session |
| `/doctor` | Checks the kit itself: .NET 10 SDK, `dotnet dnx`, bash for the hooks, the navigator, CLAUDE.md and rules, and leftover installs under the old name. Run it after installing or when something seems off |

## Skills (37)

Eleven are the workflows above. The other 26 are knowledge skills that Claude loads when the task matches. What each one teaches: [docs/reference.md](docs/reference.md#skills-in-detail).

| Topic | Skills |
|---|---|
| Architecture and structure | `architecture-advisor`, `modular-slices` |
| Language, DI, errors | `modern-csharp`, `dependency-injection`, `configuration`, `error-handling` |
| Web APIs | `minimal-api`, `openapi`, `authentication` |
| API security | `resource-authorization`, `api-hardening`, `rate-limiting` |
| Data and messaging | `ef-core`, `caching`, `messaging` |
| Resilience and observability | `resilience`, `logging`, `opentelemetry` |
| Testing | `testing`, `tdd` |
| Build, deploy, runtime | `docker`, `ci-cd`, `aspire`, `native-aot` |
| Console and desktop | `console-cli`, `desktop-mvvm` |
| Workflows | `dotnet-init`, `spec`, `scaffold`, `verify`, `build-fix`, `code-review`, `de-sloppify`, `migrate`, `wrap-up`, `doctor` |
| Learning | `instinct-system` |

## Agents (3)

Domain knowledge lives in skills. Agents exist only where a separate context or a tool restriction earns its cost.

| Agent | Use it for |
|---|---|
| [code-reviewer](agents/code-reviewer.md) | Read-only review of correctness, security and performance. Learns your conventions across sessions |
| [build-error-resolver](agents/build-error-resolver.md) | Parse errors, fix, rebuild until green |
| [refactor-cleaner](agents/refactor-cleaner.md) | Dead code and cleanup in an isolated worktree |

## Rules (8)

[coding-style](.claude/rules/coding-style.md), [architecture](.claude/rules/architecture.md), [security](.claude/rules/security.md), [testing](.claude/rules/testing.md), [performance](.claude/rules/performance.md), [error-handling](.claude/rules/error-handling.md), [packages](.claude/rules/packages.md) and [workflow](.claude/rules/workflow.md). Claude sees a short digest of them at session start; `/dotnet-init` can copy the full files into your project's `.claude/rules/` so they are always loaded. What each rule enforces: [docs/reference.md](docs/reference.md#rules-in-detail).

## Roslyn MCP server

The plugin's `.mcp.json` starts `CWM.RoslynNavigator` through `dotnet dnx CWM.RoslynNavigator@<version> --yes`, so there is no `dotnet tool install` step. A global install (`dotnet tool install -g CWM.RoslynNavigator`) still works if you prefer it. The 24 tools are read-only and return file paths, line numbers and short snippets with a `Truncated` flag, so no single call can flood your context. Highlights: `find_symbol`, `find_references`, `get_symbol_source`, `get_type_hierarchy`, `get_endpoint_map`, `get_di_registrations`, `analyze_change_impact`. All tools, flags and troubleshooting: [mcp/CWM.RoslynNavigator/README.md](mcp/CWM.RoslynNavigator/README.md).

## Hooks

Hooks run on their own (declared in [hooks/hooks.json](hooks/hooks.json), documented in [hooks/README.md](hooks/README.md)): session start, the Bash guard, formatting (edited files are formatted once at the end of each turn, not after every edit), restore after a `.csproj` change, and the slop guard. Session start, format and the slop guard each have an environment variable to turn them off, and CI runs the hook behaviour tests on every push. `hooks/` also holds optional git pre-commit hooks and `post-test-analyze.sh`, which you pipe `dotnet test` output into.

## Templates (7)

Drop-in `CLAUDE.md` files if you prefer to copy one by hand instead of running `/dotnet-init`: [web-api](templates/web-api/), [modular-monolith](templates/modular-monolith/) (the default for business apps), [blazor-app](templates/blazor-app/), [worker-service](templates/worker-service/), [class-library](templates/class-library/), [console-cli](templates/console-cli/) and [desktop-app](templates/desktop-app/).

## Runnable starter

[`starters/modular-slices`](starters/modular-slices/) is a complete solution in the kit's default architecture, installable with `dotnet new`. It contains:

- **Two modules:** Catalog and Orders, which talk through public contracts and a per-module outbox.
- **Web API:** minimal APIs with `TypedResults` + ProblemDetails, EF Core 10 on PostgreSQL, and built-in OpenAPI + Scalar.
- **Security:** owner-scoped orders (another user's order is a 404), rate limiting, and forwarded headers.
- **Tests:** xUnit v3 + Testcontainers integration tests, plus architecture tests for module boundaries.
- **Hosting and CI:** an Aspire 17 AppHost, a Dockerfile and GitHub Actions CI.
- **Claude setup:** a `CLAUDE.md` and the 8 rules in `.claude/rules/`.

```bash
dotnet new install ./starters/modular-slices      # from a clone of this repo
dotnet new cwm-modular-slices -n Acme.Shop
cd Acme.Shop && dotnet test --solution Acme.Shop.slnx   # Docker running for Testcontainers
aspire run                                        # Postgres, Migrator, Api and Worker
```

CI installs the template, generates a project under a new name, builds it with warnings as errors and runs every test on each change.

## Other agents

Claude Code is the primary target: it is the only one the evals, hook tests and session hook cover. The repo also ships config for Cursor (`.cursor/rules/dotnet-rules.md`, generated from the rules), Codex CLI (`.codex/AGENTS.md`), OpenCode (`opencode.json`) and Kimi Code (`.kimi-plugin/plugin.json`). These get the same skills and rules, and CI checks that their counts and versions match, but nobody tests them end to end; reports and fixes from their users are welcome. Details and the APM route are in [docs/reference.md](docs/reference.md#other-ai-coding-tools).

## Using it with superpowers

The kit works alongside the [superpowers](https://github.com/obra/superpowers) plugin. When superpowers is enabled, the session hook adds a short rule that splits the work. Superpowers owns *how* you work (brainstorming, plans, the TDD loop, debugging). The kit owns *what good .NET looks like* (EF Core, testing, API patterns) and its own commands (`/verify`, `/migrate`, `/scaffold`, `/build-fix`, `/doctor`). In a side-by-side test, sessions without the rule sometimes ran superpowers' brainstorming and the kit's `/spec` for the same request; with the rule, none did. `CWM_SUPERPOWERS=off` turns the rule off.

## Upgrading from dotnet-claude-kit?

The kit was renamed to dotnet-agent-kit, and the plugin ID changed with it, so an install made under the old name no longer receives updates. Reinstall it once:

```
/plugin uninstall dotnet-claude-kit@dotnet-claude-kit
/plugin marketplace remove dotnet-claude-kit
/plugin marketplace add codewithmukesh/dotnet-agent-kit
/plugin install dotnet-agent-kit@dotnet-agent-kit
```

Skills are now namespaced `dotnet-agent-kit:` (for example `/dotnet-agent-kit:verify`). The Roslyn MCP server (`CWM.RoslynNavigator`) is unchanged.

## How it stays correct

CI enforces size budgets for skills, rules and descriptions, checks generated files (Cursor rules, router snippet, session context) and runs the hook tests. A weekly workflow checks package versions and compiles the code samples, and opens an issue when something drifts. Guidance is checked against .NET 10.0.15, .NET 11.0.0, Aspire 17 and EF Core 10. Found advice that is wrong or stale? Use the [wrong-guidance issue template](.github/ISSUE_TEMPLATE/wrong-guidance.yml).

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for adding skills, agents, rules, templates and MCP tools. More docs: [reference](docs/reference.md), [shorthand guide](docs/shorthand-guide.md), [longform guide](docs/longform-guide.md), [Claude Code workflow tips](docs/claude-code-workflow.md).

## License

[MIT](LICENSE). Built by [Mukesh Murugan](https://codewithmukesh.com).
