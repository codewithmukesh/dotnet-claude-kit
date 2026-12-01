namespace ModularSlices.Modules.Catalog.Contracts;

/// <summary>The facts other modules need about a product: its price and how many are available.</summary>
public sealed record ProductSummary(Guid Id, string Name, decimal Price, int Available);
