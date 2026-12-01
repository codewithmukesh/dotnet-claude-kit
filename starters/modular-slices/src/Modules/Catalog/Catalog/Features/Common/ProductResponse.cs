using ModularSlices.Modules.Catalog.Domain;

namespace ModularSlices.Modules.Catalog.Features.Common;

/// <summary>A product as clients see it.</summary>
public sealed record ProductResponse(Guid Id, string Name, decimal Price, int Available)
{
    internal static ProductResponse From(Product product) =>
        new(product.Id, product.Name, product.Price, product.Available);
}
