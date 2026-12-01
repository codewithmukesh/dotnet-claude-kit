using ModularSlices.Modules.Catalog.Features.Common;

namespace ModularSlices.Modules.Catalog.Features.GetProduct;

internal sealed class GetProductEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/products/{id:guid}", HandleAsync)
            .AllowAnonymous()   // the catalog is public; rate limiting still applies per IP
            .WithName("GetProduct")
            .WithSummary("Gets one product");

    private static Task<Results<Ok<ProductResponse>, ProblemHttpResult>> HandleAsync(
        Guid id, GetProductHandler handler, CancellationToken ct) =>
        handler.HandleAsync(id, ct);
}
