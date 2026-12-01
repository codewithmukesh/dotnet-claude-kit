namespace ModularSlices.Modularity;

/// <summary>The modules a host added, in the order it added them.</summary>
public sealed class ModuleRegistry
{
    private readonly List<IModule> modules = [];

    public IReadOnlyList<IModule> Modules => modules;

    internal void Add(IModule module)
    {
        if (modules.Exists(m => m.GetType() == module.GetType()))
            throw new InvalidOperationException($"{module.GetType().Name} is added twice.");
        if (modules.Exists(m => m.RouteSegment == module.RouteSegment))
            throw new InvalidOperationException($"Route segment '{module.RouteSegment}' is used by two modules.");
        modules.Add(module);
    }
}
