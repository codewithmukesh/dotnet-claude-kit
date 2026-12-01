using ModularSlices.Modules.Orders.Persistence;

namespace ModularSlices.Modules.Orders;

/// <summary>Orders: placing, reading and cancelling a user's own orders.</summary>
public sealed class OrdersModule : IModule
{
    public string Name => "Orders";

    public string RouteSegment => "orders";

    public void AddServices(IServiceCollection services, IConfiguration configuration) =>
        services.AddModuleDbContext<OrdersDbContext>();
}
