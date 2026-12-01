namespace ModularSlices.Modularity.Events;

/// <summary>An event a module published, stored in the module's own outbox_messages table.</summary>
internal sealed class OutboxMessage
{
    public Guid Id { get; init; }
    public required string Type { get; init; }          // event's full type name
    public required string Payload { get; init; }       // JSON
    public DateTimeOffset OccurredAt { get; init; }
    public string? TraceParent { get; init; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public DateTimeOffset? FailedAt { get; set; }
    public string? LastError { get; set; }
}
