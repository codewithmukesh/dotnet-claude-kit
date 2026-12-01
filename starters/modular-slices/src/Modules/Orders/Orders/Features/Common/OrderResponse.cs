using ModularSlices.Modules.Orders.Domain;

namespace ModularSlices.Modules.Orders.Features.Common;

/// <summary>An order as its owner sees it.</summary>
public sealed record OrderResponse(Guid Id, Guid ProductId, int Quantity, decimal Total, DateTimeOffset PlacedAt, DateTimeOffset? CancelledAt)
{
    internal static OrderResponse From(Order order) =>
        new(order.Id, order.ProductId, order.Quantity, order.Total, order.PlacedAt, order.CancelledAt);
}
