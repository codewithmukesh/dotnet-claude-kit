using ModularSlices.Modules.Catalog.Persistence;
using ModularSlices.Modules.Orders.Contracts;

namespace ModularSlices.Modules.Catalog.Events;

/// <summary>Gives the reserved stock back when an order is cancelled.</summary>
internal sealed class ReleaseStock(CatalogDbContext db) : IEventConsumer<OrderCancelled>
{
    public async Task ConsumeAsync(OrderCancelled message, CancellationToken ct)
    {
        if (await db.Products.FirstOrDefaultAsync(p => p.Id == message.ProductId, ct) is not { } product)
            return;

        product.Release(message.Quantity);
        await db.SaveChangesAsync(ct);
    }
}
