# ADR-008: Modular Slices as the Default Architecture

## Status

Accepted (supersedes [ADR-002](002-result-over-exceptions.md) for HTTP handlers and the `IEndpointGroup` endpoint convention; refines [ADR-005](005-multi-architecture.md) by naming a default)

## Context

ADR-005 made the kit architecture-neutral: the `architecture-advisor` skill asked questions and picked between Vertical Slice Architecture (VSA), Clean Architecture, DDD and Modular Monolith. That worked for choosing, but it left two gaps:

1. **No opinion for the common case.** Most business applications we see are a handful of business areas (catalog, orders, billing, users) in one deployable, built by a small team. The advisor often landed on "VSA or Modular Monolith, depending", and Claude then had to improvise how the two combine.
2. **Two defaults that pull against the minimal API platform.** ADR-002 made a `Result<T>` type the default for expected failures, and the architecture rule made one `IEndpointGroup` class per resource the endpoint convention. Both work, but each adds a layer the framework already covers:
   - `Result<T>` needs a mapping step (`result.ToProblemDetails()`), and OpenAPI cannot see which status codes an endpoint returns unless every endpoint repeats `.Produces<T>()` calls by hand.
   - `IEndpointGroup` puts every endpoint of a resource in one file, so a resource with ten operations becomes a ten-method class that every feature change touches.

We evaluated a structure proven in a production modular monolith (a multi-tenant line-of-business system with more than a dozen modules). We call it **modular slices**: a modular monolith whose modules are built from vertical slices.

```
src/Modules/Orders/
  Orders/                          # implementation: everything internal
    OrdersModule.cs                # the only public class besides request/response records
    Features/PlaceOrder/
      PlaceOrderEndpoint.cs        # IEndpoint: route + permission + call to the handler
      PlaceOrderHandler.cs         # IHandler: the work, returns a TypedResults union
      PlaceOrderRequest.cs
      PlaceOrderRequestValidator.cs
      OrderResponse.cs
    Persistence/OrdersDbContext.cs # ModuleDbContext, schema "orders"
  Orders.Contracts/                # zero package references
    IOrders.cs                     # what other modules may call
    OrderPlaced.cs                 # integration event
```

```csharp
internal sealed class PlaceOrderHandler(OrdersDbContext db, ICatalog catalog, TimeProvider clock) : IHandler
{
    public async Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, CancellationToken ct)
    {
        if (await catalog.FindProductAsync(request.ProductId, ct) is not { } product)
            return Problems.RuleBroken("orders.product-not-found", "The product does not exist.");

        var order = Order.Place(product.Id, request.Quantity, product.Price, clock.GetUtcNow());
        db.Orders.Add(order);
        db.Publish(new OrderPlaced(order.Id, order.Total), clock);   // same transaction as the order
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/v1/orders/{order.Id}", OrderResponse.From(order));
    }
}
```

## Decision

**Modular slices is the kit's default recommendation for business applications.** VSA, Clean Architecture and DDD stay fully supported, and the `architecture-advisor` still recommends them when they fit better (a small single-area app, a team that already runs Clean Architecture, a domain with heavy invariants).

The default consists of:

1. **Two projects per module.** `<Module>` holds the implementation; `<Module>.Contracts` holds interfaces other modules may call, the records those return, and integration events. Contracts have no package, framework or implementation references.
2. **Vertical slices inside a module.** `Features/<VerbPhrase>/` holds the endpoint, handler, request, response and validator, one class per file.
3. **No mediator, no `Result<T>` library, no repositories.** A marker `IHandler` gets the handler registered. Its `HandleAsync` returns a `TypedResults` union such as `Results<Created<OrderResponse>, ProblemHttpResult>`. Handlers use their module's `DbContext` directly.
4. **Discovery by convention.** `IModule` describes a module; `builder.AddModule<OrdersModule>()` registers it with its handlers and validators; `app.MapModules()` maps every `IEndpoint` under `/api/v1/<module>`.
5. **Visibility is the boundary.** Everything in a module is `internal` except the module class and the feature request/response records.
6. **One database, one schema per module**, through a `ModuleDbContext` base class. Integration events go through a per-module outbox and inbox, delivered by a background worker.
7. **ProblemDetails with stable error codes**: `<module>.<reason>` in kebab case (`orders.product-not-found`), built by one `Problems` helper.
8. **Architecture tests** that check the boundaries by reading project files and assemblies, plus tests that prove each rule catches a deliberate violation.
9. **Strict builds**: `TreatWarningsAsErrors`, `AnalysisLevel` latest, nullable on, locked restore in CI.
10. **Separate Api, Worker and Migrator hosts** under Aspire, sharing the same modules.
11. **Integration tests** with xUnit v3, Testcontainers and `WebApplicationFactory`, no mocks and no in-memory database. Every feature is tested for success, permission refusal and validation refusal, and for cross-tenant access when the app is multi-tenant.

### Why TypedResults unions instead of `Result<T>`

- **Compile-checked responses.** `Results<Created<OrderResponse>, ProblemHttpResult>` only accepts those two results. Returning `TypedResults.Ok(...)` by mistake is a build error, not a wrong status code in production.
- **OpenAPI metadata for free.** Minimal APIs read the union and document 201 and the problem response without `.Produces()` calls.
- **No mapping layer.** There is no `Error` type to translate into HTTP. The handler states the HTTP outcome directly, which is honest: these handlers exist to serve HTTP.
- **No library.** Nothing to version, license or teach.

`Result<T>` stays the documented alternative for code that is not an HTTP handler: domain services shared by several handlers, background processing, class libraries. The `error-handling` skill covers both.

### Why no mediator

A handler is called from exactly one endpoint. A mediator adds an indirection (send a request, find the handler) and a pipeline whose only common use, validation, is handled by one endpoint filter. Injecting the handler into the endpoint keeps "go to definition" working and removes a package. The Mediator library stays documented as an option for teams that want pipeline behaviors.

### Why contracts projects

A module can only use another module through what that module chose to publish. The compiler enforces it: the implementation project is never referenced, and its types are internal anyway. Keeping contracts free of packages stops EF Core or ASP.NET Core types from leaking into the shared surface.

### When to deviate

| Situation | Use instead |
|---|---|
| One business area, a few endpoints, no plan to grow | VSA in a single project (`architecture-advisor`, `references/vertical-slice.md`); same `IEndpoint` + `IHandler` + TypedResults conventions, no module split |
| Rich invariants, aggregates and domain events at the core | DDD (`architecture-advisor`, `references/ddd.md`), still inside modules if there are several |
| Team already standardised on layers, or a library-style codebase | Clean Architecture (`architecture-advisor`, `references/clean-architecture.md`) |
| Existing codebase on `Result<T>` or `IEndpointGroup` | Keep its conventions; do not mix styles inside one module |

## Consequences

### Positive

- Adding a feature means adding a folder. No module class, `Program.cs` or registration edit.
- Claude loads one folder to understand or change a feature, which keeps context small.
- Module boundaries are enforced by the compiler and by architecture tests, not by review comments.
- Endpoint responses are type-checked and documented in OpenAPI without extra calls.
- Modules can be extracted to a service later: they already talk only through contracts and events.

### Negative

- More projects (two per module plus three hosts) than a single-project VSA app.
- The building blocks (`IModule`, discovery, `ModuleDbContext`, outbox) are code the team owns instead of a package.
- Handlers are tied to HTTP result types, so reusing one from a background job means extracting the shared logic first.
- Teams used to `Result<T>` or MediatR need to unlearn a habit.

### Mitigations

- `skills/modular-slices` documents the pattern, and its `references/` hold the full building-block, outbox, architecture-test and testing code to copy.
- `skills/scaffold` generates the feature shape, and `templates/modular-monolith` gives the CLAUDE.md for projects using it.
- The `architecture-advisor` keeps the questionnaire so small or unusual projects still get VSA, Clean Architecture or DDD.
- `Result<T>` and the Mediator library remain documented alternatives in the `error-handling` and `architecture-advisor` skills.
