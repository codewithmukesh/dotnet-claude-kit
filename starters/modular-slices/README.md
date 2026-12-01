# ModularSlices

A .NET 10 modular monolith built from vertical slices, from the free [dotnet-agent-kit](https://github.com/codewithmukesh/dotnet-claude-kit) starter.

## What's inside

- **Two modules**: Catalog (products, stock) and Orders (each user's own orders), talking only through `*.Contracts` and an outbox/inbox per module
- **Minimal APIs**: one discovered `IEndpoint` per feature, `TypedResults` unions, ProblemDetails with stable `code`s, FluentValidation filter
- **EF Core 10 + PostgreSQL**: one schema per module, optimistic concurrency, a Migrator host
- **Security defaults**: JWT bearer + permission claims, owner-scoped orders (another user's order is a 404), per-user rate limiting with `429` + `Retry-After`, forwarded headers from known proxies only, HSTS, explicit CORS, security headers
- **OpenAPI + Scalar** in Development, **Aspire 17** AppHost, OpenTelemetry service defaults
- **Tests**: xUnit v3 + Testcontainers integration tests and architecture tests that enforce module boundaries
- **Strict build**: warnings as errors, analyzers, central package versions, lock files
- A non-root Dockerfile, a GitHub Actions workflow, and a `CLAUDE.md` + `.claude/rules/` for Claude Code

## Create a project

```bash
dotnet new install CodeWithMukesh.Templates      # or: dotnet new install <path-to>/starters/modular-slices
dotnet new cwm-modular-slices -n Acme.Shop
cd Acme.Shop
```

## Run

You need the .NET 10 SDK, Docker, and the [Aspire 17 CLI](https://aspire.dev/get-started/install-cli/).

```bash
aspire run
```

Aspire starts PostgreSQL, runs the Migrator, then the Api and the Worker. Open the Scalar UI at `https://localhost:7180/scalar`.

Most endpoints need a token. Create one for local testing:

```bash
dotnet user-jwts create --project src/Api --audience api --claim permission=orders.view --claim permission=orders.manage --claim permission=catalog.manage
```

## Test

```bash
dotnet test        # needs Docker: each test project starts its own PostgreSQL container
```

## Next steps

Read `CLAUDE.md` for the conventions, then add a feature folder or a module. With the dotnet-agent-kit plugin installed, Claude Code loads the `modular-slices` skill for you.
