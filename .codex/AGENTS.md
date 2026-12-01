# Codex Agent Configuration

This project uses [dotnet-agent-kit](https://github.com/codewithmukesh/dotnet-agent-kit) for .NET development intelligence.

## Available Agents

Three agents. Domain knowledge (architecture, APIs, EF Core, testing, DevOps, desktop) lives in skills, listed below.

| Agent | File | When to Use |
|-------|------|-------------|
| code-reviewer | `agents/code-reviewer.md` | Read-only code review: correctness, maintainability, security, performance, PR review |
| build-error-resolver | `agents/build-error-resolver.md` | Autonomous build error fixing, iterative compilation repair |
| refactor-cleaner | `agents/refactor-cleaner.md` | Dead code removal, systematic cleanup, safe refactoring |

## Skills

Skills live in `skills/<skill-name>/SKILL.md` and follow the Agent Skills open standard.

### .NET Domain Skills
api-hardening, architecture-advisor, aspire, authentication, caching, ci-cd, configuration, console-cli, dependency-injection, desktop-mvvm, docker, ef-core, error-handling, logging, messaging, minimal-api, modern-csharp, modular-slices, native-aot, openapi, opentelemetry, rate-limiting, resilience, resource-authorization, testing

### Workflow Skills (each registers a slash command and carries its methodology inline)
build-fix, code-review, de-sloppify, dotnet-init, migrate, scaffold, spec, tdd, verify, wrap-up

`/verify` has `health`, `security` and `architecture` modes. `/migrate` has a `packages` mode. `/wrap-up` has a `checkpoint` mode.

### Learning Skills
instinct-system

## MCP Tools

The `cwm-roslyn-navigator` MCP server provides Roslyn-powered code intelligence:

| Tool | Purpose |
|------|---------|
| `find_symbol` | Locate where a type, method, or property is defined |
| `find_references` | Find all usages of a symbol across the solution |
| `find_implementations` | Find types implementing an interface or deriving from a base class |
| `find_callers` | Find all methods calling a specific method |
| `find_overrides` | Find overrides of virtual/abstract methods |
| `find_dead_code` | Identify unused types, methods, and properties |
| `get_symbol_detail` | Get full signature, parameters, return type, XML docs |
| `get_public_api` | Get public members of a type without reading the file |
| `get_type_hierarchy` | Get inheritance chain, interfaces, and derived types |
| `get_project_graph` | Get solution dependency tree with frameworks and references |
| `get_dependency_graph` | Get recursive call graph for a method |
| `get_diagnostics` | Get compiler and analyzer diagnostics (errors, warnings) |
| `get_test_coverage_map` | Heuristic test coverage by naming convention |
| `detect_antipatterns` | Find .NET anti-patterns via Roslyn analysis |
| `detect_circular_dependencies` | Find cycles in project or type dependencies |

Always prefer MCP tools over reading full source files to conserve context window.

## Rules

Always-applied coding conventions live in `.claude/rules/`:

- `coding-style.md` -- C# 14 style, naming, file organization
- `architecture.md` -- Modular slices, dependency direction, feature folders, data access
- `security.md` -- Secrets, input validation, auth, transport security
- `testing.md` -- Integration-first, xUnit v3, Testcontainers, AAA
- `performance.md` -- CancellationToken, TimeProvider, caching, async
- `error-handling.md` -- TypedResults unions, ProblemDetails with stable codes, exception boundaries
- `packages.md` -- Latest stable NuGet versions, central package management
- `workflow.md` -- MCP-first tools, subagent and model selection, conventional commits, hooks
