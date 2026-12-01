# [Project Name] — Modular Monolith (Modular Slices)

> Copy this file into your project root and customize the sections below.

## Project Context

This is a .NET 10 modular monolith built from vertical slices ("modular slices", the dotnet-agent-kit default, ADR-008). Each business area is a module with its own projects, database schema and public contracts. Each operation inside a module is a slice in its own folder. Modules run in one deployable but only talk through each other's contracts and integration events.

Load the `modular-slices` skill before changing structure, adding a module or adding a feature. Its `references/` folder holds the full building-block, outbox, architecture-test and testing code.

## Tech Stack

- **.NET 10** / C# 14, `net10.0`
- **ASP.NET Core Minimal APIs**: one `IEndpoint` per feature, discovered per module; handlers return `TypedResults` unions
- **Entity Framework Core 10** + PostgreSQL (Npgsql): one `DbContext` and one schema per module
- **FluentValidation**: one endpoint filter runs every request validator
- **Built-in outbox/inbox** per module, delivered by a background worker; **Hangfire** for scheduled jobs
- **Aspire**: AppHost runs Postgres, Migrator, Api and Worker
- **xUnit v3** + **Testcontainers** + **WebApplicationFactory** for tests

No mediator, no `Result<T>` library, no repositories, no messaging library.

## Solution Layout

```
Directory.Build.props                # strict build rules (see below)
Directory.Packages.props             # central package versions
src/
  Modularity/                        # IModule, IEndpoint, IHandler, discovery, ModuleDbContext,
                                     # Problems, validation filter, permissions, outbox
  Modules/
    [Module]/
      [Module]/                      # implementation; references Modularity, its own and others' Contracts
        [Module]Module.cs            # the module class: AddServices (DbContext, contract services, consumers)
        [Module]Permissions.cs       # permission constants, e.g. "orders.manage"
        Domain/                      # entities (internal)
        Features/
          [VerbPhrase]/              # e.g. PlaceOrder, CancelOrder, GetOrder, ListOrders
            [VerbPhrase]Endpoint.cs
            [VerbPhrase]Handler.cs
            [VerbPhrase]Request.cs
            [VerbPhrase]RequestValidator.cs
            [VerbPhrase]Response.cs  # only if specific to this feature
          Common/                    # responses and helpers shared by this module's features
        Events/                      # IEventConsumer<T> implementations
        Persistence/                 # [Module]DbContext, configurations, Migrations/
        Services/                    # implementations of this module's contract interfaces
      [Module].Contracts/            # NO references: interfaces, records they return, integration events
  Api/                               # HTTP host: builder.AddModule<T>() per module, app.MapModules()
  Worker/                            # same modules + AddOutboxWorker() + Hangfire jobs
  Migrator/                          # applies every module's migrations, then exits
  AppHost/                           # Aspire orchestration
  ServiceDefaults/
tests/
  Architecture.Tests/                # module boundary rules + proofs that each rule catches a violation
  Testing/                           # ApiFixture, ApiFactory, test auth, shared helpers
  [Module].Tests/
    [Module]Api.cs                   # routes and setup helpers that go through the API
    Features/[VerbPhrase]/[VerbPhrase]Tests.cs
```

## Conventions

### Modules

- A module is two projects: `[Module]` and `[Module].Contracts`. Other modules reference only the contracts.
- Contracts have no package, framework or project references except other contracts. They hold interfaces other modules may call, the records those return, and integration events.
- Everything in a module is `internal` except the module class and feature request/response records. Only the module's test assembly gets `InternalsVisibleTo`.
- A host adds a module with one line: `builder.AddModule<OrdersModule>()`. The Api calls `app.MapModules()` once, which maps every `IEndpoint` under `/api/v1/{route-segment}`, tags it with the module name and adds the validation filter.
- Never edit `Program.cs` to add a feature. Adding a feature means adding a folder.

### Features

- The endpoint is a thin adapter: route, permission, OpenAPI summary, and a call to the handler it injects.
- The handler implements the marker `IHandler`, is `internal sealed`, takes the module `DbContext` and `TimeProvider` through its primary constructor, and has one `HandleAsync` that returns a `TypedResults` union.

```csharp
internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/", HandleAsync)
            .RequirePermission(OrdersPermissions.Manage)
            .WithSummary("Places an order");

    private static Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}

internal sealed class PlaceOrderHandler(OrdersDbContext db, ICatalog catalog, TimeProvider clock) : IHandler
{
    public async Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, CancellationToken ct)
    {
        if (await catalog.FindProductAsync(request.ProductId, ct) is not { } product)
            return Problems.RuleBroken("orders.product-not-found", "The product does not exist.");

        var order = Order.Place(product.Id, request.Quantity, product.Price, clock.GetUtcNow());
        db.Orders.Add(order);
        db.Publish(new OrderPlaced(order.Id, order.Total), clock);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/v1/orders/{order.Id}", OrderResponse.From(order));
    }
}
```

- Validators check shape only (required, lengths, ranges). Handlers check business rules and never re-validate shape.
- Reads use `AsNoTracking()` and project straight to the response record.

### Errors

- Every error is ProblemDetails (RFC 9457) with a `code` extension. Clients match on `code`, never on `detail` text.
- Business codes are `<module>.<reason>` in lower-case kebab case (`orders.already-cancelled`), created through the `Problems` helper: `Problems.NotFound()`, `Problems.Forbidden()`, `Problems.Conflict(code, detail)`, `Problems.RuleBroken(code, detail)`.
- Validation failures are 400 with `code: validation-failed` and one entry per field, produced by the filter.
- A record that belongs to another tenant is a 404, never a 403.
- Unexpected exceptions reach one `IExceptionHandler`, which returns a 500 ProblemDetails and maps `DbUpdateConcurrencyException` to 409 `stale-version`. Do not catch exceptions anywhere else for control flow.

### Permissions

- Every endpoint declares a permission with `.RequirePermission([Module]Permissions.X)` or is explicitly `.AllowAnonymous()`.
- A fallback authorization policy requires an authenticated user, so a forgotten declaration still fails closed.

### Data

- One database, one schema per module. Each module `DbContext` inherits `ModuleDbContext`, which derives the schema from the class name (`OrdersDbContext` owns `orders`), keeps migrations history per schema, and adds the outbox and inbox tables.
- Use the module `DbContext` directly. No repositories, no generic `IRepository<T>`, no unit-of-work wrapper.
- Never read or write another module's tables. Call its contract interface for reads; react to its events for anything else.
- Shared behaviour goes through `ModuleDbContext` marker interfaces: `IVersioned` (optimistic concurrency), `IArchivable` (soft archive filter), `ITenantOwned` (tenant filter). Only the archive filter may be lifted, with `IgnoreQueryFilters([ModuleDbContext.ArchiveFilter])`.

### Integration events

- Events are records in the publisher's Contracts project. Their full type name is their identity in the outbox: never rename or move a published event; add a new one.
- Publish with `db.Publish(evt, clock)` before `SaveChangesAsync`, so the event commits with the change.
- Consume with `IEventConsumer<TEvent>`, registered in the consuming module: `services.AddEventConsumer<OrderPlaced, InvoiceOrders, BillingDbContext>()`. The dispatcher runs it in a transaction with an inbox row, so each event has its effect once.
- Only the Worker host delivers events. Scheduled jobs (Hangfire) also live in the Worker, with job IDs like `billing.send-reminders`.
- If events ever have to leave the process, keep the outbox and forward to a broker from the dispatcher. See the `messaging` skill.

### Hosts

- Api, Worker and Migrator add the same modules. Migrations run only in the Migrator; the AppHost starts Api and Worker with `WaitForCompletion(migrator)`.

### Build

`Directory.Build.props` sets `TreatWarningsAsErrors`, `AnalysisLevel` latest, `AnalysisMode` Recommended, `Nullable` enable, `EnforceCodeStyleInBuild`, `GenerateDocumentationFile` (so unused usings fail), and `RestorePackagesWithLockFile` with `RestoreLockedMode` in CI. Do not suppress a warning to get a green build; fix it or justify the suppression in a comment.

## Testing

- Integration tests through HTTP with `WebApplicationFactory<Program>` and a real PostgreSQL container from Testcontainers, one container per test assembly (`[assembly: AssemblyFixture(typeof(ApiFixture))]`), data reset before each test.
- No mocking frameworks for our own code and no in-memory or SQLite database. Run the real modules; set up data through the other modules' APIs.
- Every feature has at least: a success test, a permission-refusal test (403), a validation-refusal test (400 `validation-failed`), and, if the app is multi-tenant, a cross-tenant test (404). Add one test per business error code.
- Tests deliver events by calling `IOutboxDispatcher.DispatchPendingAsync`, then assert the consumer's effect through its module's API.
- `Architecture.Tests` checks that every module has both projects, modules use each other only through contracts, contracts stay plain, and module internals stay internal. Each rule has a proof test that feeds it a deliberate violation.
- Test names follow `Method_Scenario_ExpectedResult`; use `TimeProvider` (`FakeTimeProvider`) for time.

## Coding Standards

- C# 14: primary constructors, collection expressions, `field` keyword, records, pattern matching
- File-scoped namespaces; one type per file, file named after the type
- `sealed` by default, `internal` by default
- Async methods end in `Async` and take a `CancellationToken` that is passed all the way down
- `TimeProvider`, never `DateTime.Now` / `DateTime.UtcNow`
- `Guid.CreateVersion7()` for new IDs
- Comments explain why, not what

## Skills

Load these dotnet-agent-kit skills for context:

- `modular-slices` — the architecture of this solution; load it first
- `modern-csharp` — C# 14 language features and idioms
- `minimal-api` — routing, TypedResults, endpoint filters
- `error-handling` — ProblemDetails, stable error codes, the global exception handler
- `ef-core` — DbContext patterns, queries, migrations
- `messaging` — outbox/inbox details and when to add a broker
- `testing` — xUnit v3, WebApplicationFactory, Testcontainers
- `openapi` — built-in OpenAPI document and transformers
- `authentication` — JWT/OIDC and permission claims
- `aspire` — AppHost, service defaults
- `configuration` — Options pattern, per-module configuration sections
- `logging` / `opentelemetry` — structured logging and tracing
- `architecture-advisor` — DDD reference, only for a module with rich invariants; the module structure stays the same
- See `docs/claude-code-workflow.md` for parallel worktrees, verification loops and context discipline

## MCP Tools

<!-- kit:mcp-setup -->
> **Setup:** With the dotnet-agent-kit plugin installed there is nothing to set up: the plugin starts the server through `dotnet dnx` (.NET 10 SDK). Without the plugin, register it once with `claude mcp add --scope user cwm-roslyn-navigator -- dotnet dnx CWM.RoslynNavigator --yes`. Run `/doctor` if the tools are missing.
<!-- /kit:mcp-setup -->

- **Before modifying a type**: `find_symbol`, then `get_public_api`
- **Before adding a project reference**: `get_project_graph`, to confirm a module references only other modules' Contracts
- **To find features**: `find_implementations` of `IEndpoint` or `IHandler`
- **To list routes**: `get_endpoint_map`
- **After changes**: `get_diagnostics`

## Commands

```bash
dotnet build
dotnet test
dotnet test tests/[Module].Tests
aspire run                                            # everything, via Aspire (needs the Aspire CLI)

# Add a migration for one module
dotnet ef migrations add [Name] \
  --project src/Modules/[Module]/[Module] \
  --startup-project src/Migrator \
  --context [Module]DbContext \
  --output-dir Persistence/Migrations

dotnet format --verify-no-changes
```

## Adding a Module

1. Create `src/Modules/[Module]/[Module]` and `src/Modules/[Module]/[Module].Contracts` (the latter with no references).
2. Add `[Module]Module : IModule` with `Name` and `RouteSegment`, and `[Module]DbContext : ModuleDbContext`.
3. Add `builder.AddModule<[Module]Module>()` to the Api, Worker and Migrator hosts.
4. Add the first migration, then `tests/[Module].Tests` with its `AssemblyFixture`.
5. Run `Architecture.Tests`.

## Workflow

- **Plan first** for anything with 3+ steps or a boundary decision.
- **Verify before done**: `dotnet build` and `dotnet test`, including `Architecture.Tests`.
- **Fix bugs autonomously**: read the failing test or log and fix the cause.
- **Stop and re-plan** if the approach breaks down.

## Anti-patterns

Do NOT generate code that:

- References another module's implementation project, `DbContext` or internal types
- Adds packages or framework references to a Contracts project
- Makes a handler, entity, `DbContext` or service `public`
- Adds a mediator, a `Result<T>` library, or a repository between the endpoint and the `DbContext`
- Puts several operations in one endpoint class, or maps endpoints in `Program.cs`
- Returns `Results.Ok()` or untyped `IResult` instead of a `TypedResults` union
- Returns errors as free text or without a `code`
- Publishes an event after `SaveChangesAsync` or to an in-memory bus instead of the outbox
- Leaves an endpoint without a permission or explicit `AllowAnonymous`
- Runs migrations at API start-up
- Uses `DateTime.Now`, `new HttpClient()`, `async void`, `.Result` or `.Wait()`
- Uses an in-memory database or mocks of our own modules in tests
- Puts business logic in `Modularity`; it holds building blocks only
