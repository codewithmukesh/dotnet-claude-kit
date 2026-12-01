namespace ModularSlices.Modularity.Events;

/// <summary>Handles one event type. Runs in the consuming module's transaction, with its inbox row.</summary>
public interface IEventConsumer<in TEvent> where TEvent : class
{
    Task ConsumeAsync(TEvent message, CancellationToken ct);
}
