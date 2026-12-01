using ModularSlices.Modules.Catalog;
using ModularSlices.Modules.Catalog.Features.Common;
using ModularSlices.Modules.Catalog.Features.CreateProduct;

namespace ModularSlices.Catalog.Tests.Features.GetProduct;

public sealed class GetProductTests(ApiFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task GetProduct_Anonymous_ReturnsProduct()
    {
        using var admin = fixture.Factory.ClientFor("admin", CatalogPermissions.Manage);
        using var created = await admin.PostAsJsonAsync(CatalogApi.Products, new CreateProductRequest("Notebook", 5m, 3), Ct);
        var product = await created.Content.ReadFromJsonAsync<ProductResponse>(Ct);
        using var anonymous = fixture.Factory.AnonymousClient();

        using var response = await anonymous.GetAsync($"{CatalogApi.Products}/{product!.Id}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Notebook", (await response.Content.ReadFromJsonAsync<ProductResponse>(Ct))!.Name);
    }

    [Fact]
    public async Task GetProduct_UnknownId_ReturnsNotFound()
    {
        using var anonymous = fixture.Factory.AnonymousClient();

        using var response = await anonymous.GetAsync($"{CatalogApi.Products}/{Guid.CreateVersion7()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not-found", await ProblemAssert.CodeAsync(response, Ct));
    }
}
