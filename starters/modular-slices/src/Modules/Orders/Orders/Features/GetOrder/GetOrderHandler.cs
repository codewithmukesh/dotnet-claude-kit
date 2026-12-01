using ModularSlices.Modules.Orders.Features.Common;
using ModularSlices.Modules.Orders.Persistence;

namespace ModularSlices.Modules.Orders.Features.GetOrder;

internal sealed class GetOrderHandler(OrdersDbContext db, ICurrentUser user) : IHandler
{
    /// <summary>
    /// The owner is part of the query, so another user's order is simply not found (404, never 403):
    /// the response does not reveal that the ID exists.
    /// </summary>
    public async Task<Results<Ok<OrderResponse>, ProblemHttpResult>> HandleAsync(Guid id, CancellationToken ct)
    {
        var ownerId = user.Id;
        var order = await db.Orders
            .Where(o => o.Id == id && o.OwnerId == ownerId)
            .Select(o => new OrderResponse(o.Id, o.ProductId, o.Quantity, o.Total, o.PlacedAt, o.CancelledAt))
            .FirstOrDefaultAsync(ct);

        return order is null ? Problems.NotFound() : TypedResults.Ok(order);
    }
}
