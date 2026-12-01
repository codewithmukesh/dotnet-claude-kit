using ModularSlices.Modules.Catalog.Contracts;
using ModularSlices.Modules.Catalog.Persistence;

namespace ModularSlices.Modules.Catalog.Services;

/// <summary>Catalog's public contract for other modules. Read-only and projected.</summary>
internal sealed class CatalogService(CatalogDbContext db) : ICatalog
{
    public Task<ProductSummary?> FindProductAsync(Guid productId, CancellationToken ct) =>
        db.Products
            .Where(p => p.Id == productId)
            .Select(p => new ProductSummary(p.Id, p.Name, p.Price, p.Stock - p.Reserved))
            .FirstOrDefaultAsync(ct);
}
