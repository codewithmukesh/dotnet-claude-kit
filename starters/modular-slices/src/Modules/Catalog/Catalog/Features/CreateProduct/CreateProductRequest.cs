namespace ModularSlices.Modules.Catalog.Features.CreateProduct;

/// <summary>Adds a product to the catalog with its opening stock.</summary>
public sealed record CreateProductRequest(string Name, decimal Price, int Stock);
