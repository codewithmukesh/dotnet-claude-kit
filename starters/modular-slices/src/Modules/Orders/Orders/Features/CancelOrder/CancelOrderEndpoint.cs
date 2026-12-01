namespace ModularSlices.Modules.Orders.Features.CancelOrder;

internal sealed class CancelOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/{id:guid}/cancel", HandleAsync)
            .RequirePermission(OrdersPermissions.Manage)
            .WithName("CancelOrder")
            .WithSummary("Cancels one of your orders");

    private static Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id, CancelOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(id, ct);
}
