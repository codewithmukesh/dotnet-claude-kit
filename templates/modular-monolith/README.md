# Modular Monolith Template (Modular Slices)

## When to Use

This is the kit's default template for business applications (ADR-008). Use it when you are building:

- An application with several business areas (for example catalog, orders, billing, users) in one deployable
- A system that needs firm module boundaries without the cost of separate services
- An API that may later have a module extracted into its own service

For one business area with a handful of endpoints, use the `web-api` template instead: it uses the same endpoint, handler and error conventions without the module split.

## How to Use

1. Copy `CLAUDE.md` into the root of your solution.
2. Replace `[Project Name]`, `[Module]` and `[VerbPhrase]` placeholders with your names.
3. Copy the building blocks from `skills/modular-slices/references/building-blocks.md` into `src/Modularity/` (or ask Claude to scaffold them with the `scaffold` skill).
4. Remove the multi-tenant parts (`ITenantOwned`, cross-tenant tests) if your app has a single tenant.
5. Remove skill references that do not apply.

## What You Get

This template configures Claude Code to:

- Lay out each module as `[Module]` plus a reference-free `[Module].Contracts` project
- Build each operation as a folder under `Features/` with an `IEndpoint`, an `IHandler`, a request, a validator and a response
- Discover modules and features by convention: `builder.AddModule<T>()` and `app.MapModules()`, so adding a feature never edits `Program.cs`
- Return `TypedResults` unions from handlers, with no mediator and no `Result<T>` library
- Return ProblemDetails with stable `<module>.<reason>` error codes
- Keep everything `internal` except the module class and request/response records
- Give each module its own `DbContext` and schema through a `ModuleDbContext` base, used directly with no repositories
- Send integration events through a per-module outbox and inbox delivered by the Worker host, with Hangfire for scheduled jobs
- Declare a permission on every endpoint
- Run separate Api, Worker and Migrator hosts under Aspire
- Build with warnings as errors, latest analyzers, nullable on and locked restores
- Test every feature through HTTP against real PostgreSQL (Testcontainers), covering success, permission refusal, validation refusal and cross-tenant access, plus architecture tests that prove their own rules

## Customization

### Database

The template uses one PostgreSQL database with a schema per module. To use SQL Server, swap the provider in `AddModuleDbContext` and replace the `FOR UPDATE SKIP LOCKED` query in the outbox dispatcher with `WITH (UPDLOCK, READPAST, ROWLOCK)`. Separate databases per module are possible but rarely worth the operational cost while the app is one deployable.

### External messaging

The built-in outbox covers events between modules in the same process. If events must reach other services, keep the outbox and have the dispatcher forward to a broker. The `messaging` skill covers the Azure Service Bus and RabbitMQ clients and MassTransit (v9 and later need a commercial licence).

### Other internal styles

A module with heavy business invariants can use DDD aggregates inside its `Domain/` folder (`architecture-advisor` DDD reference); its features, contracts and boundaries stay the same. If your team prefers a different overall architecture, run the `architecture-advisor` skill: Clean Architecture and DDD remain supported options.
