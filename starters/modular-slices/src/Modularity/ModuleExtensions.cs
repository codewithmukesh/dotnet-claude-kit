using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using ModularSlices.Modularity.Events;

namespace ModularSlices.Modularity;

public static class ModuleExtensions
{
    public const string ApiPrefix = "/api/v1";

    public static IHostApplicationBuilder AddModule<TModule>(this IHostApplicationBuilder builder)
        where TModule : IModule, new()
    {
        var module = new TModule();
        var registry = Registry(builder.Services);
        registry.Add(module);

        var assembly = typeof(TModule).Assembly;
        builder.Services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        foreach (var handler in FeatureDiscovery.Handlers(assembly))
            builder.Services.AddScoped(handler);

        module.AddServices(builder.Services, builder.Configuration);
        return builder;
    }

    /// <summary>Maps every module under /api/v1/{segment}, tagged with its name, with request validation on.</summary>
    public static IEndpointRouteBuilder MapModules(this IEndpointRouteBuilder app)
    {
        var registry = app.ServiceProvider.GetRequiredService<ModuleRegistry>();
        var api = app.MapGroup(ApiPrefix)
            .AddEndpointFilterFactory(RequestValidation.Create)
            .ProducesValidationProblem();

        foreach (var module in registry.Modules)
        {
            var group = api.MapGroup("/" + module.RouteSegment).WithTags(module.Name);
            module.MapEndpoints(group);
            foreach (var endpoint in FeatureDiscovery.Endpoints(module.GetType().Assembly))
                endpoint.Map(group);
        }

        return app;
    }

    private static ModuleRegistry Registry(IServiceCollection services)
    {
        if (services.FirstOrDefault(d => d.ServiceType == typeof(ModuleRegistry))?.ImplementationInstance
            is ModuleRegistry existing)
            return existing;

        // Shared services, registered once when the first module is added.
        var registry = new ModuleRegistry();
        services.AddSingleton(registry);
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.TryAddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddOutbox();
        return registry;
    }
}
