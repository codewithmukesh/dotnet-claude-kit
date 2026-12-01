namespace ModularSlices.Modules.Orders.Contracts;

/// <summary>Published when an order is placed. Never rename or move: the type name is stored in the outbox.</summary>
public sealed record OrderPlaced(Guid OrderId, Guid ProductId, int Quantity, decimal Total);
