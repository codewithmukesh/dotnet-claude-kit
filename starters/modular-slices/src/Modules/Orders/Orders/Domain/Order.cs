namespace ModularSlices.Modules.Orders.Domain;

/// <summary>One user's order for one product. Only its owner can read or change it.</summary>
internal sealed class Order : IVersioned
{
    public Guid Id { get; init; }
    public required string OwnerId { get; init; }
    public Guid ProductId { get; init; }
    public int Quantity { get; init; }
    public decimal Total { get; init; }
    public DateTimeOffset PlacedAt { get; init; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public uint Version { get; private set; }

    public bool IsCancelled => CancelledAt is not null;

    public void Cancel(DateTimeOffset at) => CancelledAt = at;
}
