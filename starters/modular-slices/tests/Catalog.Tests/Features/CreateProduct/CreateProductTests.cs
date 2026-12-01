using ModularSlices.Modules.Catalog;
using ModularSlices.Modules.Catalog.Features.Common;
using ModularSlices.Modules.Catalog.Features.CreateProduct;

namespace ModularSlices.Catalog.Tests.Features.CreateProduct;

public sealed class CreateProductTests(ApiFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CreateProduct_ValidRequest_ReturnsCreatedProduct()
    {
        using var client = fixture.Factory.ClientFor("admin", CatalogPermissions.Manage);

        using var response = await client.PostAsJsonAsync(CatalogApi.Products, new CreateProductRequest("Desk lamp", 40m, 10), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = await response.Content.ReadFromJsonAsync<ProductResponse>(Ct);
        Assert.Equal(10, product!.Available);
        Assert.Equal($"/api/v1/catalog/products/{product.Id}", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task CreateProduct_WithoutManagePermission_ReturnsForbidden()
    {
        using var client = fixture.Factory.ClientFor("shopper");

        using var response = await client.PostAsJsonAsync(CatalogApi.Products, new CreateProductRequest("Desk lamp", 40m, 10), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("forbidden", await ProblemAssert.CodeAsync(response, Ct));
    }

    [Fact]
    public async Task CreateProduct_ZeroPrice_ReturnsValidationProblem()
    {
        using var client = fixture.Factory.ClientFor("admin", CatalogPermissions.Manage);

        using var response = await client.PostAsJsonAsync(CatalogApi.Products, new CreateProductRequest("Desk lamp", 0m, 10), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation-failed", await ProblemAssert.CodeAsync(response, Ct));
    }
}
