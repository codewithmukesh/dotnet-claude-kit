using ModularSlices.Modularity.Persistence;

namespace ModularSlices.Modularity.Events;

public static class EventExtensions
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Stores the event with this context's next SaveChanges, in the same transaction.</summary>
    public static void Publish<TEvent>(this ModuleDbContext db, TEvent @event, TimeProvider clock)
        where TEvent : class
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(clock);

        var now = clock.GetUtcNow();
        db.Set<OutboxMessage>().Add(new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = typeof(TEvent).FullName!,
            Payload = JsonSerializer.Serialize(@event, Json),
            OccurredAt = now,
            NextAttemptAt = now,
            TraceParent = Activity.Current?.Id,
        });
    }
}
