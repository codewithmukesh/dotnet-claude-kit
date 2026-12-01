using ModularSlices.Modules.Catalog.Contracts;
using ModularSlices.Modules.Orders.Contracts;
using ModularSlices.Modules.Orders.Domain;
using ModularSlices.Modules.Orders.Features.Common;
using ModularSlices.Modules.Orders.Persistence;

namespace ModularSlices.Modules.Orders.Features.PlaceOrder;

internal sealed class PlaceOrderHandler(OrdersDbContext db, ICatalog catalog, ICurrentUser user, TimeProvider clock) : IHandler
{
    public async Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, CancellationToken ct)
    {
        if (await catalog.FindProductAsync(request.ProductId, ct) is not { } product)
            return Problems.RuleBroken("orders.product-not-found", "The product does not exist or is no longer sold.");

        if (product.Available < request.Quantity)
            return Problems.RuleBroken("orders.out-of-stock", $"Only {product.Available} left in stock.");

        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            OwnerId = user.Id,
            ProductId = product.Id,
            Quantity = request.Quantity,
            Total = product.Price * request.Quantity,
            PlacedAt = clock.GetUtcNow(),
        };
        db.Orders.Add(order);
        db.Publish(new OrderPlaced(order.Id, order.ProductId, order.Quantity, order.Total), clock);
        await db.SaveChangesAsync(ct);   // the order and its outbox row commit together

        return TypedResults.Created($"{ModuleExtensions.ApiPrefix}/orders/{order.Id}", OrderResponse.From(order));
    }
}
