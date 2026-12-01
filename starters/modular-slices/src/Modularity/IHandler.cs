namespace ModularSlices.Modularity;

/// <summary>
/// Marks a feature handler so the module registers it as scoped. Handlers have different
/// HandleAsync signatures, so the interface has no members.
/// </summary>
#pragma warning disable CA1040 // Intentional marker interface.
public interface IHandler;
#pragma warning restore CA1040
