namespace ModularSlices.Modularity.Persistence;

/// <summary>One registered module DbContext type. Read by the Migrator and the outbox dispatcher.</summary>
public sealed record ModuleContext(Type ContextType);
