# Clean Architecture

Concentric layers with dependency inversion: Domain at the center, Infrastructure at the edge. Choose it for medium-to-high complexity, long-lived systems and teams already fluent in layers. For a new business application with several areas, `modular-slices` is the default; Clean Architecture also works inside a single module's `Domain/` and `Features/` folders when you only want its dependency rule.

## Principles

1. **Dependency inversion is the foundation.** Domain has zero project references. Application references only Domain. Infrastructure references Application. Api references Application and Infrastructure (to wire DI). The compiler enforces this through project references.
2. **Domain owns the rules.** Business logic lives in entity methods and domain services. The Domain layer knows nothing about databases, HTTP or frameworks.
3. **Use cases are the unit of work.** Each command or query is one class in Application. It orchestrates domain objects, persists through `IAppDbContext`, and returns a result. No "service" classes with 20 methods.
4. **Infrastructure is a plugin.** EF Core, email, file storage and external APIs implement interfaces owned by Application.
5. **The API layer is thin.** Endpoints map HTTP to a use case and the use case outcome to a `TypedResults` union. No business logic in endpoints.

## Project layout

```
src/
  MyApp.Domain/
    Entities/         Order.cs  OrderItem.cs
    Enums/            OrderStatus.cs
    Common/           Entity.cs  DomainError.cs
  MyApp.Application/
    Common/
      Interfaces/     IAppDbContext.cs     # DbContext abstraction (instead of repositories)
      Result.cs                            # Result / Result<T> for non-HTTP code
    Orders/
      CreateOrder/    CreateOrderCommand.cs  CreateOrderHandler.cs  CreateOrderValidator.cs
      GetOrder/       GetOrderQuery.cs       GetOrderHandler.cs     OrderDto.cs
  MyApp.Infrastructure/
    Persistence/      AppDbContext.cs  Configurations/  Migrations/
    Services/         EmailSender.cs                   # implements IEmailSender from Application
    DependencyInjection.cs
  MyApp.Api/
    Features/Orders/  CreateOrderEndpoint.cs  GetOrderEndpoint.cs
    Infrastructure/   IEndpoint.cs  EndpointExtensions.cs  Problems.cs
    Program.cs
tests/
  MyApp.Api.Tests/    # integration tests through HTTP
  MyApp.Architecture.Tests/
```

Organize Application by use case (`Orders/CreateOrder/`), not by technical type (`Commands/`, `Handlers/`, `Validators/`). Endpoints are one `IEndpoint` class per feature, discovered by `app.MapEndpoints()`; see `references/vertical-slice.md` for the discovery code.

## Patterns

### DbContext abstraction instead of repositories

`DbSet<T>` already is a repository and `DbContext` a unit of work. Application needs to depend on an abstraction of it, not on EF Core's concrete context:

```csharp
// Application/Common/Interfaces/IAppDbContext.cs
public interface IAppDbContext
{
    DbSet<Order> Orders { get; }
    DbSet<Product> Products { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

// Infrastructure/Persistence/AppDbContext.cs
internal sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IAppDbContext
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
```

Application then references `Microsoft.EntityFrameworkCore` for `DbSet<T>` and the async query extensions. That is a deliberate trade: handlers keep LINQ, projections and `AsNoTracking`, which a hand-written repository would hide. If your team forbids EF types in Application, hold that line with an architecture test rather than a repository per entity.

### A use case (command)

Application returns a small `Result<T>` because it is not an HTTP layer (the exception the kit allows to the TypedResults rule). Failures carry a stable code the endpoint can switch on:

```csharp
// Domain/Common/DomainError.cs
public sealed record DomainError(string Code, string Detail);

// Application/Common/Result.cs
public readonly record struct Result<T>(T? Value, DomainError? Error)
{
    public bool IsSuccess => Error is null;
    public static Result<T> Success(T value) => new(value, null);
    public static Result<T> Failure(string code, string detail) => new(default, new DomainError(code, detail));
}

// Application/Orders/CreateOrder/CreateOrderCommand.cs
public sealed record CreateOrderCommand(string CustomerId, List<OrderItemDto> Items);
public sealed record OrderItemDto(string ProductId, int Quantity, decimal UnitPrice);

// Application/Orders/CreateOrder/CreateOrderHandler.cs
internal sealed class CreateOrderHandler(IAppDbContext db, TimeProvider clock)
{
    public async Task<Result<Guid>> HandleAsync(CreateOrderCommand command, CancellationToken ct)
    {
        var order = Order.Create(
            command.CustomerId,
            command.Items.Select(i => new OrderItem(i.ProductId, i.Quantity, i.UnitPrice)),
            clock.GetUtcNow());

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        return Result<Guid>.Success(order.Id);
    }
}

// Application/Orders/CreateOrder/CreateOrderValidator.cs
internal sealed class CreateOrderValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.ProductId).NotEmpty();
            item.RuleFor(x => x.Quantity).GreaterThan(0);
            item.RuleFor(x => x.UnitPrice).GreaterThan(0);
        });
    }
}
```

Handlers are plain classes injected into endpoints. No mediator is needed; see the Mediator note below.

### A use case (query)

```csharp
public sealed record GetOrderQuery(Guid OrderId);
public sealed record OrderDto(Guid Id, string CustomerId, decimal Total, string Status, DateTimeOffset CreatedAt);

internal sealed class GetOrderHandler(IAppDbContext db)
{
    public async Task<Result<OrderDto>> HandleAsync(GetOrderQuery query, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking()
            .Where(o => o.Id == query.OrderId)
            .Select(o => new OrderDto(o.Id, o.CustomerId, o.Total, o.Status.ToString(), o.CreatedAt))
            .FirstOrDefaultAsync(ct);

        return order is null
            ? Result<OrderDto>.Failure("not-found", "The order does not exist.")
            : Result<OrderDto>.Success(order);
    }
}
```

Application types are `internal` and exposed to Api with `InternalsVisibleTo`, or made `public` if you prefer one fewer moving part. Pick one and let an architecture test hold it.

### Domain entity with behavior

```csharp
// Domain/Entities/Order.cs
public sealed class Order : Entity
{
    private readonly List<OrderItem> _items = [];

    private Order() { } // EF Core

    public string CustomerId { get; private set; } = null!;
    public OrderStatus Status { get; private set; }
    public decimal Total { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();

    public static Order Create(string customerId, IEnumerable<OrderItem> items, DateTimeOffset now)
    {
        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            CustomerId = customerId,
            Status = OrderStatus.Pending,
            CreatedAt = now
        };

        foreach (var item in items)
            order.AddItem(item);

        return order;
    }

    public void AddItem(OrderItem item)
    {
        _items.Add(item);
        Total = _items.Sum(i => i.Quantity * i.UnitPrice);
    }

    public DomainError? Cancel()
    {
        if (Status is not OrderStatus.Pending)
            return new DomainError("orders.cannot-cancel", "Only pending orders can be cancelled.");

        Status = OrderStatus.Cancelled;
        return null;
    }
}
```

Domain methods report rule violations as a `DomainError?` (or throw for programmer errors). They never return HTTP types. For heavier rules, see `references/ddd.md`.

### Thin endpoints that return TypedResults unions

The endpoint matches on the use case result explicitly. That is one `switch` per endpoint, not a generic result-to-HTTP mapping layer, and the return type documents every status code:

```csharp
// Api/Features/Orders/CreateOrderEndpoint.cs
internal sealed class CreateOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/orders", HandleAsync)
            .RequireAuthorization("orders.manage")
            .WithTags("Orders")
            .WithSummary("Places an order");

    private static async Task<Results<Created<Guid>, ProblemHttpResult>> HandleAsync(
        CreateOrderCommand command, CreateOrderHandler handler, CancellationToken ct)
    {
        var result = await handler.HandleAsync(command, ct);

        return result.Error is { } error
            ? Problems.RuleBroken(error.Code, error.Detail)
            : TypedResults.Created($"/api/orders/{result.Value}", result.Value);
    }
}

// Api/Features/Orders/GetOrderEndpoint.cs
private static async Task<Results<Ok<OrderDto>, ProblemHttpResult>> HandleAsync(
    Guid id, GetOrderHandler handler, CancellationToken ct)
{
    var result = await handler.HandleAsync(new GetOrderQuery(id), ct);
    return result.Error is null ? TypedResults.Ok(result.Value!) : Problems.NotFound();
}
```

`Problems` is the same helper as in `skills/modular-slices/references/building-blocks.md`.

Pragmatic alternative: let Application handlers return the `TypedResults` union directly (add `<FrameworkReference Include="Microsoft.AspNetCore.App" />` to Application). This is shorter and what `modular-slices` does, but it puts HTTP types in the layer Clean Architecture says must not know about HTTP. Choose one per codebase.

### Infrastructure DI registration

```csharp
// Infrastructure/DependencyInjection.cs
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(config.GetConnectionString("Default")));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        return services;
    }
}

// Application/DependencyInjection.cs: handlers and validators by assembly scan
public static IServiceCollection AddApplication(this IServiceCollection services)
{
    var assembly = typeof(DependencyInjection).Assembly;
    services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
    foreach (var type in assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("Handler")))
        services.AddScoped(type);
    return services;
}
```

### Enforcing the dependency rule

Project references make the arrows hard to reverse, but they do not stop Application from using EF provider types or Domain from using `Microsoft.AspNetCore`. Add architecture tests (NetArchTest or reflection over assembly references) for: Domain references nothing; Application does not reference Infrastructure or Api; Infrastructure does not reference Api. `modular-slices/references/architecture-tests.md` shows the reflection style.

### Optional: the Mediator library

If you want pipeline behaviors (validation, logging, a transaction per command), add the source-generated Mediator library (`dotnet add package Mediator.Abstractions` and `Mediator.SourceGenerator`, no `--version`; MIT). Handlers implement `IRequestHandler<TCommand, Result<T>>` and endpoints call `ISender`. MediatR v13+ is commercial, so it is not the default; see `knowledge/mediatr-to-mediator-migration.md`. Without behaviors, plain handlers are less code and easier to navigate.

## Anti-patterns

### Anemic domain model

```csharp
// BAD: entity is a data bag, the handler sets everything
public class Order
{
    public Guid Id { get; set; }
    public decimal Total { get; set; }
    public List<OrderItem> Items { get; set; } = [];
}
order.Total = order.Items.Sum(i => i.Quantity * i.UnitPrice);
order.Status = OrderStatus.Pending;

// GOOD: the entity encapsulates its rules
var order = Order.Create(customerId, items, clock.GetUtcNow());
```

### EF Core in the Domain layer

```csharp
// BAD: Domain depends on Infrastructure
public class OrderService(AppDbContext db) { }   // in MyApp.Domain

// GOOD: Domain has no persistence; Application uses IAppDbContext
internal sealed class CreateOrderHandler(IAppDbContext db, TimeProvider clock) { }
```

### Fat endpoints

```csharp
// BAD: business logic in the endpoint
app.MapPost("/orders", async (CreateOrderRequest req, AppDbContext db) =>
{
    var order = new Order { CustomerId = req.CustomerId };
    order.Total = req.Items.Sum(i => i.Quantity * i.UnitPrice);
    db.Orders.Add(order);
    await db.SaveChangesAsync();
    return TypedResults.Created($"/orders/{order.Id}", order);
});

// GOOD: the endpoint calls a use case and states the outcomes in its return type
private static async Task<Results<Created<Guid>, ProblemHttpResult>> HandleAsync(
    CreateOrderCommand command, CreateOrderHandler handler, CancellationToken ct) { /* call, match */ }
```

### Repository for every entity

```csharp
// BAD: duplicates DbSet and blocks projections, Include and ExecuteUpdate
public interface IOrderRepository { Task<Order?> GetByIdAsync(Guid id); }
public interface IProductRepository { Task<Product?> GetByIdAsync(Guid id); }

// GOOD: IAppDbContext exposes the DbSets directly
db.Orders.FirstOrDefaultAsync(o => o.Id == id, ct);
```

### Result-to-HTTP mapping layer

```csharp
// BAD: untyped IResult, status codes hidden from the compiler and OpenAPI
return result.IsSuccess ? TypedResults.Created(...) : result.ToProblemDetails();

// GOOD: explicit union in the signature, one match in the endpoint
Task<Results<Created<Guid>, ProblemHttpResult>> HandleAsync(...)
```

## Decisions

| Scenario | Recommendation |
|----------|---------------|
| Clean Architecture over single-project VSA | Medium+ domain complexity, long-lived system, team fluent in layers |
| Clean Architecture over modular slices | Existing layered codebase or team standard; one business area with deep rules |
| When to add a Domain project | Rules involve invariants across entity groups; otherwise entities can live in Application |
| `IAppDbContext` vs repositories | `IAppDbContext`; a repository only for a complex query reused by several use cases |
| Mediator vs plain handlers | Plain handlers; Mediator library only for pipeline behaviors |
| Domain events | When side effects (notifications, audit) should be decoupled; see `references/ddd.md` |
| Application returns | `Result<T>`; the endpoint matches it into a TypedResults union |
| Evolving from VSA | When handlers need shared domain logic that does not fit `Features/Common/` |
