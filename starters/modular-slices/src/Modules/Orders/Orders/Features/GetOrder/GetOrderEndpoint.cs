using ModularSlices.Modules.Orders.Features.Common;

namespace ModularSlices.Modules.Orders.Features.GetOrder;

internal sealed class GetOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/{id:guid}", HandleAsync)
            .RequirePermission(OrdersPermissions.View)
            .WithName("GetOrder")
            .WithSummary("Gets one of your orders");

    private static Task<Results<Ok<OrderResponse>, ProblemHttpResult>> HandleAsync(
        Guid id, GetOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(id, ct);
}
