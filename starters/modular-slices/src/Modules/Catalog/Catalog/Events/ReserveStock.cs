using ModularSlices.Modules.Catalog.Persistence;
using ModularSlices.Modules.Orders.Contracts;

namespace ModularSlices.Modules.Catalog.Events;

/// <summary>Reserves stock for every placed order. The dispatcher's inbox row makes a redelivery a no-op.</summary>
internal sealed class ReserveStock(CatalogDbContext db) : IEventConsumer<OrderPlaced>
{
    public async Task ConsumeAsync(OrderPlaced message, CancellationToken ct)
    {
        if (await db.Products.FirstOrDefaultAsync(p => p.Id == message.ProductId, ct) is not { } product)
            return;   // the product was removed after the order was placed; nothing to reserve

        product.Reserve(message.Quantity);
        await db.SaveChangesAsync(ct);
    }
}
