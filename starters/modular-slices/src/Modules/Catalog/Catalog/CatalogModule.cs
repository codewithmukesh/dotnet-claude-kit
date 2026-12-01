using ModularSlices.Modules.Catalog.Contracts;
using ModularSlices.Modules.Catalog.Events;
using ModularSlices.Modules.Catalog.Persistence;
using ModularSlices.Modules.Catalog.Services;
using ModularSlices.Modules.Orders.Contracts;

namespace ModularSlices.Modules.Catalog;

/// <summary>Catalog: products, prices and stock.</summary>
public sealed class CatalogModule : IModule
{
    public string Name => "Catalog";

    public string RouteSegment => "catalog";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<CatalogDbContext>();

        // What other modules may call (declared in Catalog.Contracts).
        services.AddScoped<ICatalog, CatalogService>();

        // Events from other modules this module reacts to.
        services.AddEventConsumer<OrderPlaced, ReserveStock, CatalogDbContext>();
        services.AddEventConsumer<OrderCancelled, ReleaseStock, CatalogDbContext>();
    }
}
