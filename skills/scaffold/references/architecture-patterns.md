# Architecture Patterns: /scaffold Reference

Loaded by `/scaffold` Step 4. The default is **modular slices** (ADR-008): a module made of feature folders. Single-project VSA, Clean Architecture and DDD follow as alternatives for projects that already use them or that the `architecture-advisor` steered there. The building blocks the default relies on (`IModule`, `IEndpoint`, `IHandler`, `Problems`, `RequirePermission`, `ModuleDbContext`, `db.Publish`) are defined in `skills/modular-slices/references/building-blocks.md`. If the project does not have them yet, scaffold them from there first.

## Default: Modular Slices

### Feature file placement

| File | Purpose | Visibility |
|------|---------|------------|
| `Modules/{Module}/{Module}/Features/{Verb}{Noun}/{Verb}{Noun}Endpoint.cs` | `IEndpoint`: route, permission, OpenAPI text, call to handler | `internal sealed` |
| `.../Features/{Verb}{Noun}/{Verb}{Noun}Handler.cs` | `IHandler`: the work, returns a `Results<...>` union | `internal sealed` |
| `.../Features/{Verb}{Noun}/{Verb}{Noun}Request.cs` | Request record (omit for GET by id / DELETE) | `public sealed record` |
| `.../Features/{Verb}{Noun}/{Verb}{Noun}RequestValidator.cs` | FluentValidation rules | `internal sealed` |
| `.../Features/{Verb}{Noun}/{Noun}Response.cs` | Response record; in `Features/Common/` if several features return it | `public sealed record` |
| `tests/{Module}.Tests/Features/{Verb}{Noun}/{Verb}{Noun}Tests.cs` | Success, permission refusal, validation refusal (+ cross-tenant) | `public sealed` |

One class per file. Nothing is registered by hand: `AddModule<T>()` finds handlers and validators, `MapModules()` finds endpoints.

### Endpoint

```csharp
namespace MyApp.Modules.Orders.Features.PlaceOrder;

internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/", HandleAsync)
            .RequirePermission(OrdersPermissions.Manage)
            .WithName("PlaceOrder")
            .WithSummary("Places an order");

    private static Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}
```

The route is relative: the endpoint is already inside `/api/v1/orders`. No `.Produces<T>()` calls: OpenAPI reads the union, and `MapModules` adds the 400 validation response for every endpoint.

### Handler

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
        db.Publish(new OrderPlaced(order.Id, order.Total), clock);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/v1/orders/{order.Id}", OrderResponse.From(order));
    }
}
```

Reads return `Results<Ok<T>, ProblemHttpResult>`, use `AsNoTracking()` and project straight into the response. Missing records (and other tenants' records) return `Problems.NotFound()`. Business rule failures use `Problems.Conflict` or `Problems.RuleBroken` with a `<module>.<reason>` code.

### Request, validator, response

```csharp
/// <summary>Places an order for one product.</summary>
public sealed record PlaceOrderRequest(Guid ProductId, int Quantity);

internal sealed class PlaceOrderRequestValidator : AbstractValidator<PlaceOrderRequest>
{
    public PlaceOrderRequestValidator()
    {
        RuleFor(r => r.ProductId).NotEmpty();
        RuleFor(r => r.Quantity).InclusiveBetween(1, 100);
    }
}

public sealed record OrderResponse(Guid Id, Guid ProductId, int Quantity, decimal Total, DateTimeOffset PlacedAt)
{
    internal static OrderResponse From(Order order) =>
        new(order.Id, order.ProductId, order.Quantity, order.Total, order.PlacedAt);
}
```

Never generate an empty validator. Every rule should mean something: required fields, ranges, maximum lengths matching the EF configuration.

### List endpoints

Lists take a bounded page request and return a page record:

```csharp
public sealed record PageRequest(int Page = 1, int PageSize = 20);   // validator: Page >= 1, PageSize 1..50
public sealed record Page<T>(IReadOnlyList<T> Items, int TotalCount, int PageNumber, int PageSize);

private static Task<Ok<Page<OrderSummary>>> HandleAsync(
    [AsParameters] PageRequest page, ListOrdersHandler handler, CancellationToken ct) =>
    handler.HandleAsync(page, ct);
```

### Tests

```csharp
public sealed class PlaceOrderTests(ApiFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly Guid Tenant = Guid.CreateVersion7();

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PlaceOrder_ProductExists_ReturnsCreated()
    {
        using var client = fixture.Factory.ClientWith(Tenant, OrdersPermissions.Manage, CatalogApi.Manage);
        var product = await CatalogApi.AddProductAsync(client, "Desk lamp", 40m);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(product.Id, 2), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task PlaceOrder_WithoutManagePermission_ReturnsForbidden()
    {
        using var client = fixture.Factory.ClientWith(Tenant, OrdersPermissions.View);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(Guid.CreateVersion7(), 1), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PlaceOrder_ZeroQuantity_ReturnsValidationProblem()
    {
        using var client = fixture.Factory.ClientWith(Tenant, OrdersPermissions.Manage);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(Guid.CreateVersion7(), 0), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
```

For a read or update of a tenant-owned record, add `..._FromAnotherTenant_ReturnsNotFound`. The fixture (`ApiFixture`, `ClientWith`, test auth) is in `skills/modular-slices/references/testing.md`.

### New module

| File | Purpose |
|------|---------|
| `Modules/{Module}/{Module}.Contracts/{Module}.Contracts.csproj` | `<Project Sdk="Microsoft.NET.Sdk" />`, no references |
| `Modules/{Module}/{Module}/{Module}.csproj` | References `Modularity`, its own Contracts, other modules' Contracts; `InternalsVisibleTo` the test project |
| `Modules/{Module}/{Module}/{Module}Module.cs` | `public sealed class : IModule` |
| `Modules/{Module}/{Module}/{Module}Permissions.cs` | `<module>.view`, `<module>.manage` constants |
| `Modules/{Module}/{Module}/Persistence/{Module}DbContext.cs` | `ModuleDbContext` subclass; schema comes from the name |
| `Modules/{Module}/{Module}/Persistence/Configurations/*.cs` | `IEntityTypeConfiguration<T>` per entity |
| `tests/{Module}.Tests/` | `AssemblyInfo.cs` with `[assembly: AssemblyFixture(typeof(ApiFixture))]`, `{Module}Api.cs` helpers |

```csharp
public sealed class InventoryModule : IModule
{
    public string Name => "Inventory";
    public string RouteSegment => "inventory";

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddModuleDbContext<InventoryDbContext>();
}

internal sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : ModuleDbContext(options)
{
    public DbSet<StockItem> StockItems => Set<StockItem>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
}
```

Then add `builder.AddModule<InventoryModule>();` to the Api, Worker and Migrator hosts, add both projects to the `.slnx`, and create the first migration:
`dotnet ef migrations add Initial --project src/Modules/Inventory/Inventory --startup-project src/Migrator --context InventoryDbContext`.
Run the architecture tests to confirm the new module is seen and its boundaries hold.

## Shared Shape: Entity + EF Configuration (all architectures)

Always pair an entity with an `IEntityTypeConfiguration<T>`. No data annotations on entities:

```csharp
internal sealed class Product
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal Price { get; private set; }

    public static Product Create(string name, decimal price) =>
        new() { Id = Guid.CreateVersion7(), Name = name, Price = price };
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.Price).HasPrecision(18, 2);
    }
}
```

## Alternative: Single-Project VSA

For small apps with one business area (`architecture-advisor`, `references/vertical-slice.md`). Same slice conventions as the default, without modules: no Contracts project, no `IModule`, one `AppDbContext`.

| File | Purpose |
|------|---------|
| `Features/{Noun}s/{Verb}{Noun}/{Verb}{Noun}Endpoint.cs` | `IEndpoint`, discovered by `app.MapEndpoints()` |
| `Features/{Noun}s/{Verb}{Noun}/{Verb}{Noun}Handler.cs` | `IHandler` returning a `Results<...>` union |
| `Features/{Noun}s/{Verb}{Noun}/{Verb}{Noun}Request.cs` / `...RequestValidator.cs` / `...Response.cs` | As in the default |
| `Persistence/Configurations/{Noun}Configuration.cs` | EF configuration |
| `tests/MyApp.Tests/Features/{Verb}{Noun}Tests.cs` | Integration tests |

The only difference in the endpoint is that it maps its own full route under a group:

```csharp
internal sealed class CreateProductEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/products", HandleAsync)
            .RequireAuthorization()
            .WithTags("Products")
            .WithName("CreateProduct");

    private static Task<Results<Created<ProductResponse>, ProblemHttpResult>> HandleAsync(
        CreateProductRequest request, CreateProductHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}
```

`MapEndpoints()`, the handler registration and the validation filter are shown in `architecture-advisor` `references/vertical-slice.md`.

## Alternative: Clean Architecture

Use only when the project already runs Clean Architecture (`architecture-advisor`, `references/clean-architecture.md`). Keep that codebase's own conventions; if it uses Mediator and `Result<T>`, generate those.

| File | Purpose |
|------|---------|
| `Domain/Orders/Order.cs` | Entity |
| `Application/Orders/CreateOrder/CreateOrderCommand.cs` | Command + response records |
| `Application/Orders/CreateOrder/CreateOrderHandler.cs` | Handler (Mediator or plain) |
| `Application/Orders/CreateOrder/CreateOrderValidator.cs` | Validator |
| `Infrastructure/Persistence/Configurations/OrderConfiguration.cs` | EF configuration |
| `Api/Endpoints/Orders/CreateOrderEndpoint.cs` | `IEndpoint` in the Api project |
| `tests/Api.Tests/Orders/CreateOrderTests.cs` | Integration tests |

```csharp
// Application/Orders/CreateOrder/CreateOrderHandler.cs (Mediator variant)
internal sealed class CreateOrderHandler(IAppDbContext db, TimeProvider clock)
    : IRequestHandler<CreateOrderCommand, Result<CreateOrderResponse>>
{
    public async ValueTask<Result<CreateOrderResponse>> Handle(CreateOrderCommand request, CancellationToken ct)
    {
        var order = Order.Create(request.CustomerId, request.Items, clock.GetUtcNow());
        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);
        return new CreateOrderResponse(order.Id, order.Total, order.CreatedAt);
    }
}
```

## Alternative: DDD

Uses the Clean Architecture placement, or sits inside a module of the default layout when only one module has rich rules (`architecture-advisor`, `references/ddd.md`). Domain logic lives in the aggregate; the handler loads, calls one method, saves.

```csharp
public sealed class Order : AggregateRoot
{
    private readonly List<OrderItem> items = [];
    public IReadOnlyList<OrderItem> Items => items;
    public decimal Total { get; private set; }

    public static Order Place(string customerId, IReadOnlyList<OrderLine> lines, DateTimeOffset now)
    {
        if (lines.Count == 0) throw new DomainException("An order needs at least one line.");
        var order = new Order { Id = Guid.CreateVersion7() };
        order.items.AddRange(lines.Select(OrderItem.From));
        order.Total = order.items.Sum(i => i.LineTotal);
        order.AddDomainEvent(new OrderPlacedEvent(order.Id, customerId, order.Total, now));
        return order;
    }
}
```

## Anti-patterns

### One endpoint class per resource

```csharp
// BAD: every new operation edits the same file
public sealed class OrderEndpoints : IEndpointGroup { /* MapPost, MapGet, MapPut, MapDelete... */ }

// GOOD: one IEndpoint per feature folder
internal sealed class PlaceOrderEndpoint : IEndpoint { /* one MapPost */ }
```

### Untyped results

```csharp
// BAD: OpenAPI cannot see the responses, and a wrong status compiles
private static async Task<IResult> HandleAsync(...) => Results.Ok(order);

// GOOD
private static Task<Results<Ok<OrderResponse>, ProblemHttpResult>> HandleAsync(...) => handler.HandleAsync(id, ct);
```

### Feature without tests

Always generate the feature and its tests together. A feature is not done without the success, permission and validation tests.

### Public module internals

```csharp
// BAD
public class PlaceOrderHandler { }

// GOOD
internal sealed class PlaceOrderHandler(OrdersDbContext db) : IHandler { }
```

### Entity without EF configuration

```csharp
// BAD
public class Product { [Key] public Guid Id { get; set; } [MaxLength(200)] public string Name { get; set; } = ""; }

// GOOD
internal sealed class Product { /* no attributes */ }
internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product> { /* all EF config */ }
```

## Decision Guide

| Scenario | Scaffold |
|----------|----------|
| Feature in a project with `src/Modules/` | Default feature folder in that module |
| New business area in a modular project | New module (two projects, module class, DbContext, `AddModule` in each host) |
| Small single-area API with `Features/` and no modules | Single-project VSA slice |
| Project with Domain/Application/Infrastructure/Api projects | Clean Architecture files, following that codebase's conventions |
| Aggregate-heavy domain | DDD aggregate method + thin handler |
| New entity | Entity + `IEntityTypeConfiguration<T>` + migration for the owning DbContext |
| Brand-new project | Modular slices, unless the architecture-advisor says otherwise |
| Architecture unknown | Ask first; run the architecture-advisor questionnaire |
