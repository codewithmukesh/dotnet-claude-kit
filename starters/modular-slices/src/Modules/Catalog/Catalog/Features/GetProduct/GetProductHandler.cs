using ModularSlices.Modules.Catalog.Features.Common;
using ModularSlices.Modules.Catalog.Persistence;

namespace ModularSlices.Modules.Catalog.Features.GetProduct;

internal sealed class GetProductHandler(CatalogDbContext db) : IHandler
{
    public async Task<Results<Ok<ProductResponse>, ProblemHttpResult>> HandleAsync(Guid id, CancellationToken ct)
    {
        var product = await db.Products
            .Where(p => p.Id == id)
            .Select(p => new ProductResponse(p.Id, p.Name, p.Price, p.Stock - p.Reserved))
            .FirstOrDefaultAsync(ct);

        return product is null ? Problems.NotFound() : TypedResults.Ok(product);
    }
}
