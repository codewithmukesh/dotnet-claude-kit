namespace ModularSlices.Modularity.Events;

/// <summary>Records that a consumer handled an event, so a redelivery has no second effect.</summary>
internal sealed class InboxMessage
{
    public Guid EventId { get; init; }
    public required string Consumer { get; init; }
    public DateTimeOffset ProcessedAt { get; init; }
}
