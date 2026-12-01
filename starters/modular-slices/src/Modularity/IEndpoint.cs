namespace ModularSlices.Modularity;

/// <summary>One feature's HTTP endpoint. Discovered in the module's assembly; no registration needed.</summary>
public interface IEndpoint
{
    /// <summary>Maps the route. <paramref name="endpoints"/> is already the module group /api/v1/{segment}.</summary>
    void Map(IEndpointRouteBuilder endpoints);
}
