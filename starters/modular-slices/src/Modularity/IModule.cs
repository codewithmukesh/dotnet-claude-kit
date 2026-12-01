namespace ModularSlices.Modularity;

/// <summary>A business module. Hosts add it with one line: builder.AddModule&lt;OrdersModule&gt;().</summary>
public interface IModule
{
    /// <summary>Display name and OpenAPI tag, for example "Orders".</summary>
    string Name { get; }

    /// <summary>URL segment under /api/v1, lower-case kebab case. Never changes once clients use it.</summary>
    string RouteSegment { get; }

    /// <summary>Registers the module's DbContext, contract implementations and event consumers. Runs in every host.</summary>
    void AddServices(IServiceCollection services, IConfiguration configuration);

    /// <summary>Optional: endpoints that are not features. Feature endpoints are discovered.</summary>
    void MapEndpoints(IEndpointRouteBuilder endpoints) { }
}
