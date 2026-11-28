# Modular Slices: Per-Module Outbox and Inbox

Modules talk asynchronously through integration events. Each module has its own `outbox_messages` table (events it published) and `inbox_messages` table (events its consumers have handled), both in the module's schema. A background worker delivers due events. No broker and no messaging library are needed while everything runs in one database.

## Why this design

- **Atomic publish.** `db.Publish(...)` adds an outbox row to the same `DbContext`, so the event is stored only if the business change commits. No "saved the order but lost the event" window.
- **Exactly-once effect.** Delivery is at-least-once, but each consumer runs in a transaction with its inbox row. A redelivered event finds the row and is skipped.
- **Modules stay independent.** The publisher knows nothing about consumers; consumers depend only on the publisher's contracts project.
- **Traceable.** The publisher's trace context is stored with the event, so one trace shows the request and everything it caused.

## Event records

Events live in the publisher's `Contracts` project. The full type name is the event's identity in the outbox, so never rename or move a published event; add a new one instead.

```csharp
namespace MyApp.Modules.Orders.Contracts;

/// <summary>Published when an order is placed. Never rename or move: the type name is stored in the outbox.</summary>
public sealed record OrderPlaced(Guid OrderId, decimal Total);
```

Keep payloads small: IDs and the facts that changed, not whole entities.

## Tables

```csharp
namespace MyApp.Modularity.Events;

internal sealed class OutboxMessage
{
    public Guid Id { get; init; }
    public required string Type { get; init; }          // event's full type name
    public required string Payload { get; init; }       // JSON
    public Guid? TenantId { get; init; }                // consumers run inside the same tenant
    public DateTimeOffset OccurredAt { get; init; }
    public string? TraceParent { get; init; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public DateTimeOffset? FailedAt { get; set; }
    public string? LastError { get; set; }
}

internal sealed class InboxMessage
{
    public Guid EventId { get; init; }
    public required string Consumer { get; init; }
    public DateTimeOffset ProcessedAt { get; init; }
}

internal static class OutboxTables
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(outbox =>
        {
            outbox.ToTable("outbox_messages");
            outbox.Property(m => m.Type).HasMaxLength(300);
            outbox.Property(m => m.Payload).HasColumnType("jsonb");
            outbox.Property(m => m.LastError).HasMaxLength(2000);
            // The dispatcher's query: pending and due, oldest first.
            outbox.HasIndex(m => m.NextAttemptAt).HasFilter("processed_at IS NULL AND failed_at IS NULL");
        });

        modelBuilder.Entity<InboxMessage>(inbox =>
        {
            inbox.ToTable("inbox_messages");
            inbox.HasKey(m => new { m.EventId, m.Consumer });
            inbox.Property(m => m.Consumer).HasMaxLength(300);
        });
    }
}
```

`ModuleDbContext.OnModelCreating` calls `OutboxTables.Configure`, so every module migration creates both tables in that module's schema.

## Publishing

```csharp
public static class EventExtensions
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Stores the event with this context's next SaveChanges, in the same transaction.</summary>
    public static void Publish<TEvent>(this ModuleDbContext db, TEvent @event, TimeProvider clock)
        where TEvent : class
    {
        var now = clock.GetUtcNow();
        db.Set<OutboxMessage>().Add(new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = typeof(TEvent).FullName!,
            Payload = JsonSerializer.Serialize(@event, Json),
            TenantId = db.Tenant?.TenantId,
            OccurredAt = now,
            NextAttemptAt = now,
            TraceParent = Activity.Current?.Id,
        });
    }
}
```

In a handler:

```csharp
db.Orders.Add(order);
db.Publish(new OrderPlaced(order.Id, order.Total), clock);
await db.SaveChangesAsync(ct);   // order and outbox row commit together
```

## Consuming

```csharp
/// <summary>Handles one event type. Runs in the consuming module's transaction, with its inbox row.</summary>
public interface IEventConsumer<in TEvent> where TEvent : class
{
    Task ConsumeAsync(TEvent message, CancellationToken ct);
}

internal sealed record ConsumerRegistration(
    Type EventType, Type ConsumerType, Type ContextType,
    Func<IServiceProvider, object, CancellationToken, Task> Invoke);

public static class EventConsumerExtensions
{
    public static IServiceCollection AddEventConsumer<TEvent, TConsumer, TContext>(this IServiceCollection services)
        where TEvent : class
        where TConsumer : class, IEventConsumer<TEvent>
        where TContext : ModuleDbContext
    {
        services.TryAddScoped<TConsumer>();
        services.AddSingleton(new ConsumerRegistration(
            typeof(TEvent), typeof(TConsumer), typeof(TContext),
            (provider, message, ct) => provider.GetRequiredService<TConsumer>().ConsumeAsync((TEvent)message, ct)));
        return services;
    }
}
```

A consumer in the Billing module, reacting to Orders:

```csharp
namespace MyApp.Modules.Billing.Events;

/// <summary>Raises an invoice for every placed order. Safe to run twice: it checks for an existing invoice.</summary>
internal sealed class InvoiceOrders(BillingDbContext db, TimeProvider clock) : IEventConsumer<OrderPlaced>
{
    public async Task ConsumeAsync(OrderPlaced message, CancellationToken ct)
    {
        if (await db.Invoices.AnyAsync(i => i.OrderId == message.OrderId, ct))
            return;

        db.Invoices.Add(Invoice.For(message.OrderId, message.Total, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
    }
}

// BillingModule.AddServices
services.AddEventConsumer<OrderPlaced, InvoiceOrders, BillingDbContext>();
```

The consumer saves through its own module's context. The dispatcher has already opened a transaction on that context and adds the inbox row before committing.

## Dispatching

```csharp
public sealed class OutboxOptions
{
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);
    public int MaxAttempts { get; set; } = 8;
    public int BatchSize { get; set; } = 50;
    public TimeSpan FirstRetryDelay { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(30);

    public TimeSpan RetryDelay(int attempts) =>
        TimeSpan.FromTicks(Math.Min(FirstRetryDelay.Ticks * (long)Math.Pow(2, attempts - 1), MaxRetryDelay.Ticks));
}

public interface IOutboxDispatcher
{
    /// <summary>Delivers every due event in every module. Tests call this directly.</summary>
    Task<int> DispatchPendingAsync(CancellationToken ct);
}

internal sealed partial class OutboxDispatcher(
    IServiceScopeFactory scopes,
    IEnumerable<ModuleContext> modules,
    IEnumerable<ConsumerRegistration> registrations,
    IOptions<OutboxOptions> options,
    TimeProvider clock,
    ILogger<OutboxDispatcher> logger) : IOutboxDispatcher
{
    private readonly ILookup<string, ConsumerRegistration> consumers =
        registrations.ToLookup(r => r.EventType.FullName!, StringComparer.Ordinal);

    public async Task<int> DispatchPendingAsync(CancellationToken ct)
    {
        var handled = 0;
        foreach (var module in modules)
        {
            int taken;
            do
            {
                taken = await DispatchModuleAsync(module.ContextType, ct);
                handled += taken;
            }
            while (taken == options.Value.BatchSize && !ct.IsCancellationRequested);
        }

        return handled;
    }

    private async Task<int> DispatchModuleAsync(Type contextType, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = (ModuleDbContext)scope.ServiceProvider.GetRequiredService(contextType);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // SKIP LOCKED lets several workers share one outbox without taking the same rows.
        // The schema comes from the context's type name, never from input; only the time is a parameter.
        var sql = $$"""
            SELECT * FROM "{{db.Schema}}".outbox_messages
            WHERE processed_at IS NULL AND failed_at IS NULL AND next_attempt_at <= {0}
            ORDER BY occurred_at, id
            LIMIT {{options.Value.BatchSize}}
            FOR UPDATE SKIP LOCKED
            """;
        var batch = await db.Set<OutboxMessage>()
            .FromSqlRaw(sql, clock.GetUtcNow())
            .ToListAsync(ct);

        foreach (var message in batch)
            await DeliverAsync(message, ct);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return batch.Count;
    }

    private async Task DeliverAsync(OutboxMessage message, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        try
        {
            foreach (var consumer in consumers[message.Type])
                await ConsumeOnceAsync(consumer, message, ct);

            message.ProcessedAt = now;   // also when nobody consumes it yet: logged, not retried forever
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            message.Attempts++;
            message.LastError = ex.GetType().Name;   // never store ex.Message raw: it can contain user data
            if (message.Attempts >= options.Value.MaxAttempts)
            {
                message.FailedAt = now;
                LogFailed(logger, ex, message.Type, message.Id, message.Attempts);
            }
            else
            {
                message.NextAttemptAt = now + options.Value.RetryDelay(message.Attempts);
            }
        }
    }

    private async Task ConsumeOnceAsync(ConsumerRegistration consumer, OutboxMessage message, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();   // set the tenant from message.TenantId here
        var db = (ModuleDbContext)scope.ServiceProvider.GetRequiredService(consumer.ContextType);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var name = consumer.ConsumerType.FullName!;
        if (await db.Set<InboxMessage>().AnyAsync(i => i.EventId == message.Id && i.Consumer == name, ct))
            return;   // already handled

        var @event = JsonSerializer.Deserialize(message.Payload, consumer.EventType, EventExtensions.Json)!;
        await consumer.Invoke(scope.ServiceProvider, @event, ct);

        db.Set<InboxMessage>().Add(new InboxMessage { EventId = message.Id, Consumer = name, ProcessedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Event {EventType} {EventId} failed {Attempts} times and is marked failed")]
    private static partial void LogFailed(ILogger logger, Exception exception, string eventType, Guid eventId, int attempts);
}
```

## The worker loop

```csharp
internal sealed partial class OutboxWorker(IOutboxDispatcher dispatcher, IOptions<OutboxOptions> options, ILogger<OutboxWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollInterval);
        do
        {
            try
            {
                await dispatcher.DispatchPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // A database blip must not stop delivery for good; the next tick tries again.
                LogRoundFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "An outbox delivery round failed; retrying on the next tick")]
    private static partial void LogRoundFailed(ILogger logger, Exception exception);
}

public static class OutboxExtensions
{
    /// <summary>Every host can publish. Only the Worker host delivers.</summary>
    internal static IServiceCollection AddOutbox(this IServiceCollection services)
    {
        services.AddOptions<OutboxOptions>().BindConfiguration("Outbox");
        services.TryAddSingleton<IOutboxDispatcher, OutboxDispatcher>();
        return services;
    }

    public static IServiceCollection AddOutboxWorker(this IServiceCollection services) =>
        services.AddHostedService<OutboxWorker>();
}
```

## Scheduled and recurring jobs

The outbox handles "something happened, react to it". For "do this every night" or "send this reminder on Friday", use Hangfire with PostgreSQL storage in the Worker host, or a `BackgroundService` with a `PeriodicTimer` for one or two simple loops. Hangfire gives retries, a dashboard and cron schedules without writing them yourself. Each module registers its own recurring jobs in `AddServices`, with job IDs shaped like `<module>.<job>` (`billing.send-overdue-reminders`).

## Testing events

Tests do not run the worker. They act through the API, then deliver explicitly and assert on the consumer's effect:

```csharp
await client.PostAsJsonAsync("/api/v1/orders", new PlaceOrderRequest(productId, 2), ct);

var dispatcher = fixture.Factory.Services.GetRequiredService<IOutboxDispatcher>();
await dispatcher.DispatchPendingAsync(ct);

var invoices = await client.GetFromJsonAsync<List<InvoiceResponse>>("/api/v1/billing/invoices", ct);
Assert.Single(invoices!);
```

Also test that a redelivered event has no second effect (dispatch, reset `processed_at`, dispatch again) for any consumer whose effect would be harmful twice.

## When to move to a broker

Stay on the built-in outbox while all modules share one database and one deployable. Add a broker when a module is extracted to its own service or another system must receive the events. At that point, keep the outbox (it still guarantees the event is stored with the change) and have the dispatcher forward events to the broker instead of calling consumers in-process. For the broker client, use the Azure Service Bus or RabbitMQ .NET clients directly, or MassTransit if you want sagas and a transport abstraction (MassTransit v9 and later need a commercial licence; v8 remains open source).
