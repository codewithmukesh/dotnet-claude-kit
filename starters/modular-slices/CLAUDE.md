# ModularSlices — Modular Monolith (Modular Slices)

## Project Context

This is a .NET 10 modular monolith built from vertical slices ("modular slices", the dotnet-agent-kit default, ADR-008). Each business area is a module with its own projects, database schema and public contracts. Each operation inside a module is a slice in its own folder. Modules run in one deployable but only talk through each other's contracts and integration events.

It started from the dotnet-agent-kit `cwm-modular-slices` starter with two sample modules: **Catalog** (products, prices, stock) and **Orders** (a user's own orders). Orders reads prices through `Catalog.Contracts` and publishes `OrderPlaced` / `OrderCancelled` to its outbox; the Worker delivers them to Catalog, which reserves and releases stock.

Load the `modular-slices` skill before changing structure, adding a module or adding a feature. Its `references/` folder holds the full building-block, outbox, architecture-test and testing code this solution was built from.

## Tech Stack

- **.NET 10** / C# 14, `net10.0`, SDK pinned by `global.json` (10.0.x, even when a newer SDK is installed)
- **ASP.NET Core Minimal APIs**: one `IEndpoint` per feature, discovered per module; handlers return `TypedResults` unions
- **Entity Framework Core 10** + PostgreSQL (Npgsql): one `DbContext` and one schema per module, snake_case names
- **FluentValidation**: one endpoint filter runs every request validator
- **Built-in outbox/inbox** per module, delivered by the Worker host
- **JWT bearer** auth with permission claims; owner-scoped data; per-user / per-IP rate limiting
- **Built-in OpenAPI** + **Scalar** (Development only); never Swashbuckle
- **Aspire 17**: AppHost runs Postgres, Migrator, Api and Worker
- **xUnit v3** + **Testcontainers** + **WebApplicationFactory** for tests; custom architecture tests

No mediator, no `Result<T>` library, no repositories, no messaging library.

## Solution Layout

```
ModularSlices.slnx
global.json                          # SDK 10.0.x + Microsoft.Testing.Platform runner
Directory.Build.props                # strict build rules (see below)
Directory.Packages.props             # central package versions (exact; Microsoft.* / EF Core on 10.x)
src/
  Modularity/                        # IModule, IEndpoint, IHandler, discovery, ModuleDbContext,
                                     # Problems, validation filter, permissions, ICurrentUser, outbox
  Modules/
    Catalog/
      Catalog/                       # implementation; references Modularity, Catalog.Contracts, Orders.Contracts
      Catalog.Contracts/             # ICatalog, ProductSummary (no references)
    Orders/
      Orders/                        # implementation; references Modularity, Orders.Contracts, Catalog.Contracts
      Orders.Contracts/              # OrderPlaced, OrderCancelled (no references)
  Api/                               # HTTP host: AddModule<T>() per module, MapModules(), Security/ (hardening, rate limits)
  Worker/                            # same modules + AddOutboxWorker()
  Migrator/                          # applies every module's migrations, then exits
  AppHost/                           # Aspire 17 (Microsoft.NET.Sdk + AddDotnetProject)
  ServiceDefaults/                   # OpenTelemetry, health checks, service discovery, HTTP resilience
tests/
  Architecture.Tests/                # module boundary rules + proofs that each rule catches a violation
  Testing/                           # ApiFixture, ApiFactory, TestAuth, ProblemAssert
  Catalog.Tests/
  Orders.Tests/
```

Inside a module: `[Module]Module.cs`, `[Module]Permissions.cs`, `Domain/`, `Features/[VerbPhrase]/` (Endpoint, Handler, Request, RequestValidator), `Features/Common/`, `Events/` (consumers), `Persistence/` (DbContext, design-time factory, `Migrations/`), `Services/` (contract implementations).

## Conventions

### Modules

- A module is two projects: `[Module]` and `[Module].Contracts`. Other modules reference only the contracts.
- Contracts have no package, framework or project references except other contracts. They hold interfaces other modules may call, the records those return, and integration events.
- Everything in a module is `internal` except the module class and feature request/response records. Only the module's test assembly gets `InternalsVisibleTo`.
- A host adds a module with one line: `builder.AddModule<OrdersModule>()`. The Api calls `app.MapModules()` once, which maps every `IEndpoint` under `/api/v1/{route-segment}`, tags it with the module name and adds the validation filter.
- Never edit `Program.cs` to add a feature. Adding a feature means adding a folder.

### Features

- The endpoint is a thin adapter: route, permission, OpenAPI summary, and a call to the handler it injects.
- The handler implements the marker `IHandler`, is `internal sealed`, takes the module `DbContext`, `ICurrentUser` and `TimeProvider` through its primary constructor, and has one `HandleAsync` that returns a `TypedResults` union.
- Validators check shape only (required, lengths, ranges). Handlers check business rules and never re-validate shape.
- Reads project straight to the response record (`Select`), so nothing is tracked.

### Who sees what (resource authorization)

- User-owned rows carry an `OwnerId` taken from the token (`ICurrentUser.Id`), never from the request body.
- Every by-id query includes the owner: `db.Orders.Where(o => o.Id == id && o.OwnerId == ownerId)`. Another user's order is `Problems.NotFound()` (404), never 403: the response must not reveal that the ID exists.
- Every owner-scoped feature has a test where user B asks for user A's record and gets 404, and the record is unchanged.

### Errors

- Every error is ProblemDetails (RFC 9457) with a `code` extension. Clients match on `code`, never on `detail` text.
- Business codes are `<module>.<reason>` in lower-case kebab case (`orders.already-cancelled`), created through the `Problems` helper: `Problems.NotFound()`, `Problems.Forbidden()`, `Problems.Conflict(code, detail)`, `Problems.RuleBroken(code, detail)`.
- Validation failures are 400 with `code: validation-failed` and one entry per field, produced by the filter.
- Unexpected exceptions reach one `IExceptionHandler`, which returns a 500 ProblemDetails and maps `DbUpdateConcurrencyException` to 409 `stale-version`. Do not catch exceptions anywhere else for control flow.

### Permissions and API hardening

- Every endpoint declares a permission with `.RequirePermission([Module]Permissions.X)` or is explicitly `.AllowAnonymous()`. A fallback policy requires an authenticated user, and an architecture test fails on any module endpoint that declares neither.
- `src/Api/Security/` holds the host-wide defaults: forwarded headers from known proxies only (`KnownProxies` / `KnownIPNetworks` from config; `KnownNetworks` is obsolete in .NET 10), HSTS + HTTPS redirection outside Development, an explicit CORS origin list, security headers, and a 1 MB request body limit (`Kestrel:Limits` in appsettings).
- Rate limiting: one global fixed-window limiter partitioned by user ID, falling back to client IP for anonymous calls; 429 with `Retry-After` and ProblemDetails. Counters are per instance, so N instances allow N times the limit; enforce a hard global limit at the gateway. Add a stricter named policy (`RequireRateLimiting`) for login or password-reset endpoints if this API ever hosts them.

### Data

- One database, one schema per module. Each module `DbContext` inherits `ModuleDbContext`, which derives the schema from the class name (`OrdersDbContext` owns `orders`), keeps migrations history per schema, and adds the outbox and inbox tables.
- Use the module `DbContext` directly. No repositories, no generic `IRepository<T>`, no unit-of-work wrapper.
- Never read or write another module's tables. Call its contract interface for reads; react to its events for anything else.
- Shared behaviour goes through `ModuleDbContext` marker interfaces: `IVersioned` (optimistic concurrency on `xmin`), `IArchivable` (named "archive" query filter, lifted only with `IgnoreQueryFilters([ModuleDbContext.ArchiveFilter])`).

### Integration events

- Events are records in the publisher's Contracts project. Their full type name is their identity in the outbox: never rename or move a published event; add a new one.
- Publish with `db.Publish(evt, clock)` before `SaveChangesAsync`, so the event commits with the change.
- Consume with `IEventConsumer<TEvent>`, registered in the consuming module: `services.AddEventConsumer<OrderPlaced, ReserveStock, CatalogDbContext>()`. The dispatcher runs it in a transaction with an inbox row, so each event has its effect once.
- Only the Worker host delivers events. For scheduled jobs, add Hangfire (PostgreSQL storage) to the Worker, with job IDs like `orders.expire-carts`.
- If events ever have to leave the process, keep the outbox and forward to a broker from the dispatcher. See the `messaging` skill.

### Hosts

- Api, Worker and Migrator add the same modules. Migrations run only in the Migrator; the AppHost starts Api and Worker with `WaitForCompletion(migrator)`.
- The AppHost uses the Aspire 17 shape: a `Microsoft.NET.Sdk` project with `Aspire.Hosting.AppHost` / `Aspire.Hosting.Dotnet` packages and `AddDotnetProject("api", "../Api/Api.csproj")`. `Aspire.AppHost.Sdk` and `AddProject<T>` are deprecated in 17.0.

### Build

`Directory.Build.props` sets `TreatWarningsAsErrors`, `AnalysisLevel` latest, `AnalysisMode` Recommended, `Nullable` enable, `EnforceCodeStyleInBuild`, `GenerateDocumentationFile` (so unused usings fail), and `RestorePackagesWithLockFile` with `RestoreLockedMode` in CI. After changing a package version, run `dotnet restore` and commit the updated `packages.lock.json` files. Do not suppress a warning to get a green build; fix it or justify the suppression in a comment.

## Testing

- Integration tests through HTTP with `WebApplicationFactory<Program>` and a real PostgreSQL container from Testcontainers, one container per test assembly (`[assembly: AssemblyFixture(typeof(ApiFixture))]`), data reset before each test with Respawn.
- Tests inside one assembly share that database, so each test assembly turns off in-assembly parallelism (`[assembly: Xunit.v3.Parallelization(Mode = ParallelMode.None)]`). Assemblies still run in parallel, each with its own container.
- No mocking frameworks for our own code and no in-memory or SQLite database. Run the real modules; set up data through the other modules' APIs.
- Every feature has at least: a success test, a permission-refusal test (403), a validation-refusal test (400 `validation-failed`), and for owner-scoped data an other-user test (404). Add one test per business error code.
- Sign in with `fixture.Factory.ClientFor("alice", permissions...)`; `AnonymousClient()` has no user.
- Tests deliver events by calling `IOutboxDispatcher.DispatchPendingAsync`, then assert the consumer's effect through its module's API.
- `Architecture.Tests` checks that every module has both projects, modules use each other only through contracts, contracts stay plain, module internals stay internal, and every endpoint declares access. Each rule has a proof test that feeds it a deliberate violation.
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
- `resource-authorization` — owner scoping, 404 for another user's data, resource-based handlers
- `api-hardening` — forwarded headers, HSTS, CORS, body limits, security headers, production errors
- `rate-limiting` — partitions, auth-endpoint limits, 429 + Retry-After, multiple instances
- `modern-csharp` — C# 14 language features and idioms
- `minimal-api` — routing, TypedResults, endpoint filters
- `error-handling` — ProblemDetails, stable error codes, the global exception handler
- `ef-core` — DbContext patterns, queries, migrations
- `messaging` — outbox/inbox details and when to add a broker
- `testing` — xUnit v3, WebApplicationFactory, Testcontainers
- `openapi` — built-in OpenAPI document and Scalar
- `authentication` — JWT/OIDC and permission claims
- `aspire` — AppHost, service defaults
- `configuration` — Options pattern, per-module configuration sections
- `logging` / `opentelemetry` — structured logging and tracing

## MCP Tools

With the dotnet-agent-kit plugin installed there is nothing to set up: the plugin starts the `cwm-roslyn-navigator` server through `dotnet dnx`. Without the plugin, register it once with `claude mcp add --scope user cwm-roslyn-navigator -- dotnet dnx CWM.RoslynNavigator --yes`.

- **Before modifying a type**: `find_symbol`, then `get_public_api`
- **Before adding a project reference**: `get_project_graph`, to confirm a module references only other modules' Contracts
- **To find features**: `find_implementations` of `IEndpoint` or `IHandler`
- **To list routes**: `get_endpoint_map`
- **After changes**: `get_diagnostics`

## Commands

```bash
dotnet build
dotnet test                                           # needs Docker for Testcontainers
dotnet test --project tests/Orders.Tests
aspire run                                            # everything via Aspire (needs the Aspire 17 CLI)

# Add a migration for one module (the module's design-time factory supplies the context)
dotnet tool restore
dotnet ef migrations add [Name] \
  --project src/Modules/[Module]/[Module] \
  --startup-project src/Modules/[Module]/[Module] \
  --output-dir Persistence/Migrations

dotnet format --verify-no-changes
```

## Adding a Module

1. Create `src/Modules/[Module]/[Module]` and `src/Modules/[Module]/[Module].Contracts` (the latter with no references), and add both to `ModularSlices.slnx`.
2. Add `[Module]Module : IModule` with `Name` and `RouteSegment`, `[Module]DbContext : ModuleDbContext` and its design-time factory.
3. Add `builder.AddModule<[Module]Module>()` to the Api, Worker and Migrator hosts.
4. Add the first migration, then `tests/[Module].Tests` with its `AssemblyFixture` and parallelization attributes.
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
- Loads a user-owned row by ID alone, takes the owner from the request, or answers another user's row with 403
- Publishes an event after `SaveChangesAsync` or to an in-memory bus instead of the outbox
- Leaves an endpoint without a permission or explicit `AllowAnonymous`
- Trusts forwarded headers from any address, or uses `AllowAnyOrigin()`
- Runs migrations at API start-up
- Uses `DateTime.Now`, `new HttpClient()`, `async void`, `.Result` or `.Wait()`
- Uses an in-memory database or mocks of our own modules in tests
- Puts business logic in `Modularity`; it holds building blocks only
