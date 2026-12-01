using ModularSlices.Modules.Catalog.Domain;
using ModularSlices.Modules.Catalog.Features.Common;
using ModularSlices.Modules.Catalog.Persistence;

namespace ModularSlices.Modules.Catalog.Features.CreateProduct;

internal sealed class CreateProductHandler(CatalogDbContext db) : IHandler
{
    public async Task<Created<ProductResponse>> HandleAsync(CreateProductRequest request, CancellationToken ct)
    {
        var product = new Product
        {
            Id = Guid.CreateVersion7(),
            Name = request.Name,
            Price = request.Price,
            Stock = request.Stock,
        };
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"{ModuleExtensions.ApiPrefix}/catalog/products/{product.Id}", ProductResponse.From(product));
    }
}
