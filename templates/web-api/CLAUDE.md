# [Project Name] — Web API

> Copy this file into your project root and customize the sections below.

## Project Context

This is a .NET 10 REST API covering a single business area. It uses the kit's default endpoint conventions: one folder per feature, an `IEndpoint` and an `IHandler` per feature, handlers that return `TypedResults` unions, and ProblemDetails with stable error codes. A single-area app skips the module split. When the app grows several business areas (orders, billing, users), move to the `modular-monolith` template and the `modular-slices` skill; the feature folders carry over unchanged.

If your domain or team calls for something else, run the `architecture-advisor` skill. The architecture section lists Clean Architecture and DDD layouts as alternatives; delete the ones you do not use.

## Tech Stack

- **.NET 10** / C# 14
- **ASP.NET Core Minimal APIs** — one `IEndpoint` per feature, discovered with `app.MapEndpoints()`; handlers return `TypedResults` unions
- **Entity Framework Core** — default ORM with PostgreSQL/SQL Server, `DbContext` used directly
- **Plain handler classes** (marker `IHandler`) injected into endpoints — no mediator, no `Result<T>` library
- **FluentValidation** — request validation through one endpoint filter
- **Serilog** — structured logging
- **xUnit v3** + **Testcontainers** — testing

## Architecture

Choose one of the following structures and delete the others:

### Option A: Feature slices in one project (default)

```
src/
  [ProjectName].Api/
    Features/
      [VerbPhrase]/             # e.g. PlaceOrder, GetOrder, CancelOrder
        [VerbPhrase]Endpoint.cs
        [VerbPhrase]Handler.cs
        [VerbPhrase]Request.cs
        [VerbPhrase]RequestValidator.cs
        [VerbPhrase]Response.cs
      Common/                   # responses and helpers shared by several features
    Infrastructure/             # IEndpoint, IHandler, discovery, RequestValidation, Problems
    Persistence/                # AppDbContext, configurations, migrations
    Program.cs                  # registers handlers and validators, then app.MapEndpoints()
```

```csharp
internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/api/orders", HandleAsync)
            .RequireAuthorization("orders.manage")
            .WithSummary("Places an order");

    private static Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}

internal sealed class PlaceOrderHandler(AppDbContext db, TimeProvider clock) : IHandler
{
    public async Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, CancellationToken ct)
    {
        if (await db.Products.FindAsync([request.ProductId], ct) is not { } product)
            return Problems.RuleBroken("orders.product-not-found", "The product does not exist.");

        var order = Order.Place(product, request.Quantity, clock.GetUtcNow());
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/orders/{order.Id}", OrderResponse.From(order));
    }
}
```

The building blocks (`IEndpoint`, `IHandler`, discovery, the validation filter, `Problems`) match `skills/modular-slices/references/building-blocks.md`, without `IModule`.

### Option B: Clean Architecture (when the team is standardised on layers)

```
src/
  [ProjectName].Domain/         # Entities, interfaces, domain logic (no dependencies)
  [ProjectName].Application/    # Use cases, DTOs, validation (references Domain)
  [ProjectName].Infrastructure/ # EF Core, external services (references Application + Domain)
  [ProjectName].Api/            # Endpoints, middleware (references all)
```

### Option C: DDD + Clean Architecture (best for complex domains)

```
src/
  [ProjectName].Domain/         # Aggregates, value objects, domain events, domain services
  [ProjectName].Application/    # Use cases orchestrating aggregates
  [ProjectName].Infrastructure/ # Persistence, external service adapters
  [ProjectName].Api/            # Thin endpoints
```

### Tests

```
tests/
  [ProjectName].Api.Tests/      # (or [ProjectName].Tests for CA/DDD)
    Features/
      [Feature]/
        [Operation]Tests.cs
    Fixtures/
      ApiFixture.cs             # WebApplicationFactory + Testcontainers
```

## Coding Standards

- **C# 14 features** — Use primary constructors, collection expressions, `field` keyword, records, pattern matching
- **File-scoped namespaces** — Always
- **`var` for obvious types** — Use explicit types when the type isn't clear from context
- **Naming** — PascalCase for public members, `_camelCase` for private fields, suffix async methods with `Async`
- **No regions** — Ever
- **No comments for obvious code** — Only comment "why", never "what"
- **`internal sealed` by default** — Only request/response records need to be public

## Errors

- Every error is ProblemDetails (RFC 9457) with a `code` extension that clients match on.
- Business codes look like `<area>.<reason>` in kebab case (`orders.already-cancelled`) and are built with the `Problems` helper.
- Validation failures are 400 with `code: validation-failed`, produced by the validation filter.
- Unexpected exceptions reach one `IExceptionHandler` (`AddExceptionHandler` + `UseExceptionHandler`) that returns a 500 ProblemDetails. No try/catch for flow control.
- `Result<T>` is fine in domain services or background code that is not an HTTP handler; handlers return `TypedResults` unions.

## Skills

Load these dotnet-agent-kit skills for context:

- `modern-csharp` — C# 14 language features and idioms
- `vertical-slice` — Feature folders with `IEndpoint` + `IHandler` in a single project
- `modular-slices` — When the app grows several business areas
- `architecture-advisor` — If you are unsure this layout fits
- `clean-architecture` — Layered project structure with dependency inversion (if using CA)
- `ddd` — Aggregates, value objects, domain events (if using DDD)
- `minimal-api` — Endpoint routing, TypedResults, OpenAPI metadata
- `ef-core` — DbContext patterns, query optimization, migrations
- `testing` — xUnit v3, WebApplicationFactory, Testcontainers
- `error-handling` — TypedResults unions, ProblemDetails with stable codes, global exception handler
- `authentication` — JWT/OIDC if auth is needed
- `logging` — Serilog, OpenTelemetry
- `configuration` — Options pattern, secrets management
- `dependency-injection` — Service registration patterns
- `workflow-mastery` — Parallel worktrees, verification loops, subagent patterns, context discipline
- `instinct-system` — Capture corrections, instincts, and discoveries as persistent learning
- `wrap-up` — Structured session handoff to `.claude/handoff.md`

## MCP Tools

> **Setup:** Install once globally with `dotnet tool install -g CWM.RoslynNavigator` and register with `claude mcp add --scope user cwm-roslyn-navigator -- cwm-roslyn-navigator --solution ${workspaceFolder}`. After that, these tools are available in every .NET project.

Use `cwm-roslyn-navigator` tools to minimize token consumption:

- **Before modifying a type** — Use `find_symbol` to locate it, `get_public_api` to understand its surface
- **Before adding a reference** — Use `find_references` to understand existing usage
- **To understand architecture** — Use `get_project_graph` to see project dependencies
- **To find implementations** — Use `find_implementations` instead of grep for interface/abstract class implementations
- **To check for errors** — Use `get_diagnostics` after changes

## Commands

```bash
# Build
dotnet build

# Run (development)
dotnet run --project src/[ProjectName].Api

# Run tests
dotnet test

# Add EF migration
dotnet ef migrations add [Name] --project src/[ProjectName].Api

# Apply migrations
dotnet ef database update --project src/[ProjectName].Api

# Format check
dotnet format --verify-no-changes
```

## Workflow

- **Plan first** — Enter plan mode for any non-trivial task (3+ steps or architecture decisions). Iterate until the plan is solid before writing code.
- **Verify before done** — Run `dotnet build` and `dotnet test` after changes. Use `get_diagnostics` via MCP to catch warnings. Ask: "Would a staff engineer approve this?"
- **Fix bugs autonomously** — When given a bug report, investigate and fix it without hand-holding. Check logs, errors, failing tests — then resolve them.
- **Stop and re-plan** — If implementation goes sideways, STOP and re-plan. Don't push through a broken approach.
- **Use subagents** — Offload research, exploration, and parallel analysis to subagents. One task per subagent for focused execution.
- **Learn from corrections** — After any correction, capture the pattern in memory so the same mistake never recurs.

## Anti-patterns

Do NOT generate code that:

- Defines endpoints in Program.cs — use one `IEndpoint` per feature, discovered by `app.MapEndpoints()`
- Manually wires MapGroup calls in Program.cs — Program.cs should never change when adding endpoints
- Adds a mediator or `Result<T>` mapping between endpoint and handler — inject the handler and return its `TypedResults` union
- Returns errors without a stable `code` in ProblemDetails
- Leaves an endpoint without `RequireAuthorization(...)` or an explicit `AllowAnonymous()`
- Uses `DateTime.Now` — use `TimeProvider` injection instead
- Creates `new HttpClient()` — use `IHttpClientFactory`
- Uses `async void` — always return `Task`
- Blocks with `.Result` or `.Wait()` — await instead
- Uses `Results.Ok()` — use `TypedResults.Ok()` for OpenAPI
- Returns domain entities from endpoints — always map to response DTOs
- Creates repository abstractions over EF Core — use DbContext directly
- Uses in-memory database for tests — use Testcontainers
- Catches bare `Exception` — catch specific types, let the global handler catch the rest
- Uses string interpolation in log messages — use structured logging templates
