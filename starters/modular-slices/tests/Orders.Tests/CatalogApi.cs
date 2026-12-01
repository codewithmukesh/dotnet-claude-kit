namespace ModularSlices.Orders.Tests;

/// <summary>
/// Sets up Catalog data through Catalog's API. Catalog's permission constants are internal to Catalog,
/// so the string is written here, and the DTOs are local: Orders tests never reach into Catalog's code.
/// </summary>
internal static class CatalogApi
{
    public const string Manage = "catalog.manage";
    private const string Products = "/api/v1/catalog/products";

    public static async Task<Product> AddProductAsync(HttpClient client, string name, decimal price, int stock, CancellationToken ct)
    {
        using var response = await client.PostAsJsonAsync(Products, new { name, price, stock }, ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Product>(ct))!;
    }

    public static async Task<Product> GetProductAsync(HttpClient client, Guid id, CancellationToken ct) =>
        (await client.GetFromJsonAsync<Product>($"{Products}/{id}", ct))!;

    internal sealed record Product(Guid Id, string Name, decimal Price, int Available);
}
