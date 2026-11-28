---
alwaysApply: true
description: >
  Enforces the modular-slices default, one IEndpoint per feature, no repository
  over EF Core, dependency direction, and contracts-only module boundaries.
---

# Architecture Rules

## Default: Modular Slices

- **Recommend modular slices first for business applications (ADR-008), then confirm with the architecture-advisor skill.** A module per business area, vertical slices inside each module. VSA in one project, Clean Architecture and DDD remain options when the advisor's questions point to them. Never assume: an existing codebase keeps its own conventions.

## Data Access

- **No repository pattern over EF Core.** `DbContext` is already a Unit of Work + Repository. Wrapping it adds indirection with no value and prevents access to EF Core features like change tracking, batching, and compiled queries.

```csharp
// DO — inject DbContext directly
public sealed class OrderService(AppDbContext db)
{
    public Task<Order?> GetAsync(Guid id, CancellationToken ct) =>
        db.Orders.FindAsync([id], ct).AsTask();
}

// DON'T — generic repository wrapping EF
public interface IRepository<T> { Task<T?> GetByIdAsync(Guid id); }
```

## Endpoint Organization

- **One `IEndpoint` per feature, in that feature's folder.** `Features/PlaceOrder/PlaceOrderEndpoint.cs` maps one route, declares its permission, and calls its `IHandler`. One file per operation means a change touches one folder.
- **Discovery, not wiring.** Hosts call `builder.AddModule<TModule>()` per module and `app.MapModules()` once; both scan the module assembly for `IEndpoint`, `IHandler` and validators. A single-project app calls one `app.MapEndpoints()` that scans for `IEndpoint`. Program.cs never changes when a feature is added.
- **Never define endpoints inline in Program.cs, and never add per-resource `MapGroup` / `Map*Endpoints()` calls there.** Both drift out of sync with the features and grow without bound.

```csharp
// DO: one discovered endpoint per feature
internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/", HandleAsync).RequirePermission(OrdersPermissions.Manage);

    private static Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}

// DON'T: manual wiring in Program.cs
app.MapGroup("/api/orders").MapOrderEndpoints();
```

## Project Organization

- **Feature folders over layer folders.** Vertical slices keep related code together, reducing the number of files you touch per feature.

```
# DO                                # DON'T
Modules/Orders/Orders/Features/     Controllers/
  PlaceOrder/                         OrdersController.cs
    PlaceOrderEndpoint.cs           Services/
    PlaceOrderHandler.cs              OrderService.cs
    PlaceOrderRequest.cs            Repositories/
    PlaceOrderRequestValidator.cs     OrderRepository.cs
```

- **Dependency direction is inward.** Domain depends on nothing. Application depends on Domain. Infrastructure depends on Application. Presentation depends on Application. Never reverse these arrows.
- **Modules meet only through `<Module>.Contracts`.** A module references another module's contracts project, never its implementation. Contracts have no package or framework references. Cross-module writes go through integration events published to the module's outbox.
- **`internal` by default inside a module.** Only the module class and feature request/response records are public. Architecture tests enforce both rules.

## Shared Kernel

- **Shared code holds contracts and building blocks, never business logic.** Contracts projects hold interfaces, records and integration events; the shared `Modularity` project holds plumbing (discovery, `ModuleDbContext`, outbox, `Problems`). Domain logic belongs in the owning module, or it becomes hidden coupling.

```csharp
// DO: an event record in Orders.Contracts
public sealed record OrderPlaced(Guid OrderId, decimal Total);

// DON'T: business rules in a shared project
public static class PricingCalculator { /* business rules */ }
```
