namespace ModularSlices.Modules.Orders.Contracts;

/// <summary>Published when an order is cancelled. Never rename or move: the type name is stored in the outbox.</summary>
public sealed record OrderCancelled(Guid OrderId, Guid ProductId, int Quantity);
