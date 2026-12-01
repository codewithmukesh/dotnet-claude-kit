using ModularSlices.Modules.Orders.Contracts;
using ModularSlices.Modules.Orders.Persistence;

namespace ModularSlices.Modules.Orders.Features.CancelOrder;

internal sealed class CancelOrderHandler(OrdersDbContext db, ICurrentUser user, TimeProvider clock) : IHandler
{
    public async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(Guid id, CancellationToken ct)
    {
        var ownerId = user.Id;
        var order = await db.Orders.FirstOrDefaultAsync(o => o.Id == id && o.OwnerId == ownerId, ct);
        if (order is null)
            return Problems.NotFound();   // someone else's order looks exactly like a missing one

        if (order.IsCancelled)
            return Problems.Conflict("orders.already-cancelled", "The order is already cancelled.");

        order.Cancel(clock.GetUtcNow());
        db.Publish(new OrderCancelled(order.Id, order.ProductId, order.Quantity), clock);
        await db.SaveChangesAsync(ct);

        return TypedResults.NoContent();
    }
}
