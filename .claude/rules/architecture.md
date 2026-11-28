---
alwaysApply: true
description: >
  Enforces the modular-slices default, one IEndpoint per feature, no repository
  over EF Core, dependency direction, and contracts-only module boundaries.
---

# Architecture Rules

- **Recommend modular slices first for business applications (ADR-008), then confirm with the architecture-advisor skill.** VSA, Clean Architecture and DDD stay options when the advisor's questions point to them. An existing codebase keeps its own conventions.
- **Feature folders, not layer folders.** `Features/PlaceOrder/` holds the endpoint, handler, request, response and validator, so a change touches one folder.
- **One `IEndpoint` per feature, found by discovery.** Hosts call `builder.AddModule<TModule>()` and `app.MapModules()` (or `app.MapEndpoints()` in a single project). Never map endpoints inline in Program.cs or add per-resource `MapGroup`/`Map*Endpoints()` calls there; they drift and grow without bound.
- **Handlers are plain classes behind a marker `IHandler`; no mediator by default.** A direct call is easier to read, debug and test.
- **No repository or unit-of-work over EF Core.** `DbContext` already is both; a wrapper hides change tracking, `ExecuteUpdateAsync` and compiled queries.
- **Modules meet only through `<Module>.Contracts`.** Never reference another module's implementation project or its tables. Cross-module writes go through integration events on the module's outbox.
- **`internal` by default inside a module.** Only the module class and request/response records are public; architecture tests enforce it.
- **Dependencies point inward.** Domain depends on nothing; never let it reference infrastructure.
- **Shared projects hold contracts and plumbing, never business rules.** Business logic in a shared project is hidden coupling.

```csharp
// DO: one discovered endpoint per feature, DbContext used directly by the handler
internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/", (PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
            handler.HandleAsync(request, ct)).RequirePermission(OrdersPermissions.Manage);
}

// DON'T
app.MapGroup("/api/orders").MapOrderEndpoints();
public interface IRepository<T> { Task<T?> GetByIdAsync(Guid id); }
```
