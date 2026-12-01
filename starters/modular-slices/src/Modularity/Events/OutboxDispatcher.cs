using ModularSlices.Modularity.Persistence;

namespace ModularSlices.Modularity.Events;

/// <summary>
/// Delivers due outbox events to their consumers, at least once. Each consumer runs in its own
/// transaction together with its inbox row, so the effect happens exactly once.
/// </summary>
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
#pragma warning disable EF1002 // The interpolated parts are the module schema (from a type name) and a config integer, never user input.
        var batch = await db.Set<OutboxMessage>()
            .FromSqlRaw(sql, clock.GetUtcNow())
            .ToListAsync(ct);
#pragma warning restore EF1002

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
        await using var scope = scopes.CreateAsyncScope();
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
