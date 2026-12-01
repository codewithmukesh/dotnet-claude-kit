namespace ModularSlices.Modules.Catalog.Contracts;

/// <summary>What other modules may ask Catalog, in process. Implemented inside the Catalog module.</summary>
public interface ICatalog
{
    /// <summary>The product, or null when it does not exist or is no longer sold.</summary>
    Task<ProductSummary?> FindProductAsync(Guid productId, CancellationToken ct);
}
