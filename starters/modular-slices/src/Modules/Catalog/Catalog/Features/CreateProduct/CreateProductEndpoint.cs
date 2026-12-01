using ModularSlices.Modules.Catalog.Features.Common;

namespace ModularSlices.Modules.Catalog.Features.CreateProduct;

internal sealed class CreateProductEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/products", HandleAsync)
            .RequirePermission(CatalogPermissions.Manage)
            .WithName("CreateProduct")
            .WithSummary("Adds a product to the catalog");

    private static Task<Created<ProductResponse>> HandleAsync(
        CreateProductRequest request, CreateProductHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}
