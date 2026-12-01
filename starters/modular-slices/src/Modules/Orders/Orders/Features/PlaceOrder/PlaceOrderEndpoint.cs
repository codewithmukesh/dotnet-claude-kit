using ModularSlices.Modules.Orders.Features.Common;

namespace ModularSlices.Modules.Orders.Features.PlaceOrder;

internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/", HandleAsync)
            .RequirePermission(OrdersPermissions.Manage)
            .WithName("PlaceOrder")
            .WithSummary("Places an order");

    private static Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}
