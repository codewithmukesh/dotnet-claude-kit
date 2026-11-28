# Domain-Driven Design (tactical patterns)

Aggregates, value objects, domain events and domain services for domains whose rules go beyond CRUD. These patterns work in two places:

- **Inside a modular-slices module.** Put the model in the module's `Domain/` folder; handlers load an aggregate through the module's `DbContext`, call its methods, and return a `TypedResults` union. Only integration events cross the module boundary (via `<Module>.Contracts` and the outbox).
- **With Clean Architecture.** The model lives in the Domain project; see `references/clean-architecture.md` for the layers around it.

Use DDD only for the parts of the system that earn it. A settings table or an audit log stays a plain entity.

## Principles

1. **Aggregates define consistency boundaries.** An aggregate is a cluster of entities and value objects changed as one unit, in one transaction. Consistency across aggregates is eventual.
2. **The aggregate root is the only entry point.** Child entities are never loaded or changed on their own. The root enforces every invariant of the aggregate.
3. **Value objects over primitives.** `Money`, `EmailAddress` and `OrderNumber` are not `decimal` and `string`: they carry validation, equality and behavior. Use records.
4. **Domain events decouple side effects within a context.** When something meaningful happens (`OrderPlaced`), the aggregate raises an event; reactions subscribe to it. Events that leave the context are integration events, a separate type.
5. **Use the `DbContext` as the repository.** `DbContext` already loads and saves aggregates as a unit. A repository adds nothing unless you need to hide a complex query reused by many handlers; if you add one, one per aggregate root, never per entity.

## Patterns

### Aggregate root

The root owns all access to its children. Rule violations come back as a `DomainError` (code plus detail), which the handler turns into a `Problems.*` response. Programmer errors (null, negative where impossible) throw.

```csharp
// Domain/Common/DomainError.cs
public sealed record DomainError(string Code, string Detail);

// Domain/Orders/Order.cs
public sealed class Order : AggregateRoot
{
    private readonly List<OrderLine> _lines = [];

    private Order() { } // EF Core

    public OrderNumber Number { get; private set; }
    public CustomerId CustomerId { get; private set; }
    public Money Total { get; private set; } = Money.Zero("USD");
    public OrderStatus Status { get; private set; }
    public DateTimeOffset PlacedAt { get; private set; }
    public IReadOnlyList<OrderLine> Lines => _lines.AsReadOnly();

    public static Order Place(CustomerId customerId, OrderNumber number, DateTimeOffset now)
    {
        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            CustomerId = customerId,
            Number = number,
            Status = OrderStatus.Placed,
            PlacedAt = now
        };

        order.Raise(new OrderPlaced(order.Id, customerId, now));
        return order;
    }

    public DomainError? AddLine(ProductId productId, int quantity, Money unitPrice)
    {
        if (Status is not OrderStatus.Placed)
            return new DomainError("orders.not-editable", "A confirmed or cancelled order cannot change.");

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);

        if (_lines.Find(l => l.ProductId == productId) is { } existing)
            existing.IncreaseQuantity(quantity);
        else
            _lines.Add(new OrderLine(productId, quantity, unitPrice));

        RecalculateTotal();
        return null;
    }

    public DomainError? Confirm()
    {
        if (Status is not OrderStatus.Placed)
            return new DomainError("orders.cannot-confirm", "Only placed orders can be confirmed.");
        if (_lines.Count == 0)
            return new DomainError("orders.empty", "An order with no lines cannot be confirmed.");

        Status = OrderStatus.Confirmed;
        Raise(new OrderConfirmed(Id));
        return null;
    }

    private void RecalculateTotal() =>
        Total = _lines.Aggregate(Money.Zero(Total.Currency), (sum, line) => sum + line.Subtotal);
}
```

A handler calls it and states the outcomes in its return type:

```csharp
internal sealed class ConfirmOrderHandler(OrdersDbContext db) : IHandler
{
    public async Task<Results<Ok<OrderResponse>, ProblemHttpResult>> HandleAsync(Guid id, CancellationToken ct)
    {
        if (await db.Orders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct) is not { } order)
            return Problems.NotFound();

        if (order.Confirm() is { } error)
            return Problems.Conflict(error.Code, error.Detail);

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(OrderResponse.From(order));
    }
}
```

In a Clean Architecture solution the same handler lives in Application and returns `Result<T>`; the endpoint maps it.

### Value objects as records

```csharp
// Domain/Common/Money.cs
public sealed record Money
{
    public decimal Amount { get; }
    public string Currency { get; }

    public Money(decimal amount, string currency)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        Amount = amount;
        Currency = currency.ToUpperInvariant();
    }

    public static Money Zero(string currency) => new(0, currency);

    public static Money operator +(Money left, Money right) =>
        left.Currency == right.Currency
            ? new Money(left.Amount + right.Amount, left.Currency)
            : throw new InvalidOperationException($"Cannot add {left.Currency} and {right.Currency}");
}
```

`EmailAddress`, `OrderNumber` and friends follow the same shape: sealed record, validation in the constructor, no setters, no identity.

### Strongly-typed IDs

Prevent passing a `ProductId` where a `CustomerId` is expected:

```csharp
public readonly record struct CustomerId(Guid Value)
{
    public static CustomerId New() => new(Guid.CreateVersion7());
}

public readonly record struct ProductId(Guid Value)
{
    public static ProductId New() => new(Guid.CreateVersion7());
}

public readonly record struct OrderNumber(string Value);
```

Map them in EF Core with converters and map value objects as complex properties:

```csharp
using Microsoft.EntityFrameworkCore.Metadata.Builders;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasKey(o => o.Id);

        builder.Property(o => o.CustomerId).HasConversion(id => id.Value, v => new CustomerId(v));
        builder.Property(o => o.Number).HasConversion(n => n.Value, v => new OrderNumber(v)).HasMaxLength(50);

        builder.ComplexProperty(o => o.Total, money =>
        {
            money.Property(m => m.Amount).HasColumnName("Total").HasPrecision(18, 2);
            money.Property(m => m.Currency).HasColumnName("Currency").HasMaxLength(3);
        });

        builder.HasMany(o => o.Lines).WithOne().HasForeignKey("OrderId");
        builder.Navigation(o => o.Lines).AutoInclude();
    }
}
```

### Domain events

The aggregate records events; a `SaveChanges` interceptor dispatches them to in-process handlers inside the same transaction, so a failing handler rolls back the change. No mediator is needed.

```csharp
// Domain/Common/AggregateRoot.cs
using Microsoft.EntityFrameworkCore.Diagnostics;

public abstract class AggregateRoot : Entity
{
    private readonly List<IDomainEvent> _events = [];

    public IReadOnlyList<IDomainEvent> DomainEvents => _events.AsReadOnly();

    protected void Raise(IDomainEvent domainEvent) => _events.Add(domainEvent);

    public void ClearDomainEvents() => _events.Clear();
}

public interface IDomainEvent;

public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken ct);
}

// Domain/Orders/Events/OrderPlaced.cs
public sealed record OrderPlaced(Guid OrderId, CustomerId CustomerId, DateTimeOffset PlacedAt) : IDomainEvent;

// Persistence/DomainEventInterceptor.cs
internal sealed class DomainEventInterceptor(IServiceProvider services) : SaveChangesInterceptor
{
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (eventData.Context is { } db)
        {
            // Handlers may raise more events, so loop until none are left.
            while (db.ChangeTracker.Entries<AggregateRoot>()
                       .Select(e => e.Entity).Where(a => a.DomainEvents.Count > 0).ToList() is { Count: > 0 } aggregates)
            {
                var events = aggregates.SelectMany(a => a.DomainEvents).ToList();
                aggregates.ForEach(a => a.ClearDomainEvents());

                foreach (var domainEvent in events)
                {
                    var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
                    foreach (dynamic handler in services.GetServices(handlerType))
                        await handler.HandleAsync((dynamic)domainEvent, ct);
                }
            }
        }

        return await base.SavingChangesAsync(eventData, result, ct);
    }
}
```

Register the interceptor with `options.AddInterceptors(...)` and handlers with an assembly scan. Reflection dispatch is fine at this volume; if it shows up in a profile, generate the dispatch table once at startup.

Domain events stay inside one context. To tell another module, write an integration event from a handler of the domain event: in modular slices that is `db.Publish(new OrderPlaced(...), clock)` into the module outbox (see `modular-slices/references/outbox.md`). Do not publish domain events across a boundary directly, because that couples other modules to your internal model.

The source-generated Mediator library (`dotnet add package Mediator.Abstractions` and `Mediator.SourceGenerator`, no `--version`) can replace the interceptor's dispatch with `INotification` and `IPublisher` if the solution already uses it. It is not required for DDD.

### Domain services

For logic that does not belong to one aggregate. Take domain interfaces, return value objects, hold no state:

```csharp
// Domain/Orders/Services/PricingService.cs
public sealed class PricingService(IDiscountPolicy discountPolicy)
{
    public Money CalculatePrice(ProductId productId, int quantity, Money unitPrice, CustomerId customerId)
    {
        var subtotal = new Money(unitPrice.Amount * quantity, unitPrice.Currency);
        var discount = discountPolicy.GetDiscount(customerId, productId, quantity);
        return new Money(subtotal.Amount * (1 - discount), subtotal.Currency);
    }
}
```

### Referencing other aggregates by ID

Aggregates hold the ID of another aggregate, never the object. That keeps each aggregate loadable on its own and its transaction small:

```csharp
public sealed class Order : AggregateRoot
{
    public CustomerId CustomerId { get; private set; }   // not Customer Customer
}
```

When a handler needs data from another aggregate, load it in the handler and pass the values in. Across modules, call the other module's contract interface instead.

## Anti-patterns

### Oversized aggregates

```csharp
// BAD: Customer owns everything the customer touches
public class Customer : AggregateRoot
{
    public List<Order> Orders { get; } = [];
    public List<Payment> Payments { get; } = [];
    public ShoppingCart Cart { get; set; }
}

// GOOD: small aggregates linked by ID
public class Customer : AggregateRoot
{
    public CustomerName Name { get; private set; }
    public EmailAddress Email { get; private set; }
}
```

### Domain events for logic inside one aggregate

```csharp
// BAD: an event, then a handler that recalculates the total of the same aggregate
Raise(new OrderLineAdded(line));

// GOOD: call the private method directly
_lines.Add(line);
RecalculateTotal();
```

### Value objects with identity

```csharp
// BAD: an Id makes it an entity
public record Address { public Guid Id { get; init; } public string Street { get; init; } = ""; }

// GOOD: defined by its attributes
public sealed record Address(string Street, string City, string PostalCode, string Country);
```

### Anemic aggregates

```csharp
// BAD: public setters, a service does the work, no invariant is checked
public class Order : AggregateRoot { public OrderStatus Status { get; set; } }
order.Status = OrderStatus.Confirmed;

// GOOD: behavior on the aggregate
if (order.Confirm() is { } error) return Problems.Conflict(error.Code, error.Detail);
```

### A repository per aggregate by reflex

```csharp
// BAD: wraps DbSet and hides Include, projections and ExecuteUpdate
public interface IOrderRepository { Task<Order?> GetAsync(Guid id); Task AddAsync(Order order); }

// GOOD: the handler uses the DbContext directly
await db.Orders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct);
```

## Decisions

| Scenario | Recommendation |
|----------|---------------|
| When to use DDD | Complex domain, rules beyond CRUD, specialized vocabulary |
| When not to | Simple CRUD, settings, audit logs, read models: plain entities |
| Where it lives | Inside the module that owns the complexity, or the Domain project in Clean Architecture |
| Value objects | Any concept with validation or attribute-based equality |
| Aggregate size | One root plus zero to three child entities; always load the whole aggregate |
| Domain event vs integration event | Domain: inside one context, same transaction. Integration: crosses modules, goes through the outbox |
| Strongly-typed IDs | For root IDs that cross boundaries; optional for child entities |
| Repository vs `DbContext` | `DbContext` directly; a repository only for a complex query reused by many handlers |
| Rule violations | Return `DomainError?`; handler maps to `Problems.*`; throw only for programmer errors |
| Domain services | Only when logic needs several aggregates or external data the aggregate must not know |
