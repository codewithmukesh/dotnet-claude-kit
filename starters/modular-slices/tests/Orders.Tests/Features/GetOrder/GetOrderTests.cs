using ModularSlices.Modules.Orders.Features.Common;

namespace ModularSlices.Orders.Tests.Features.GetOrder;

public sealed class GetOrderTests(ApiFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task GetOrder_OwnOrder_ReturnsOrder()
    {
        using var alice = fixture.Factory.ClientFor("alice", [.. OrdersApi.Shopper, CatalogApi.Manage]);
        var product = await CatalogApi.AddProductAsync(alice, "Desk lamp", 40m, stock: 5, Ct);
        var placed = await OrdersApi.PlaceAsync(alice, product.Id, 1, Ct);

        using var response = await alice.GetAsync($"{OrdersApi.Orders}/{placed.Id}", Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<OrderResponse>(Ct);
        Assert.Equal(placed.Id, order!.Id);
    }

    [Fact]
    public async Task GetOrder_AnotherUsersOrder_ReturnsNotFound()
    {
        // User A places an order; user B, fully signed in with the same permissions, asks for it by ID.
        using var alice = fixture.Factory.ClientFor("alice", [.. OrdersApi.Shopper, CatalogApi.Manage]);
        using var bob = fixture.Factory.ClientFor("bob", OrdersApi.Shopper);
        var product = await CatalogApi.AddProductAsync(alice, "Desk lamp", 40m, stock: 5, Ct);
        var alicesOrder = await OrdersApi.PlaceAsync(alice, product.Id, 1, Ct);

        using var response = await bob.GetAsync($"{OrdersApi.Orders}/{alicesOrder.Id}", Ct);

        // 404, never 403: the answer must not reveal that the order exists.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not-found", await ProblemAssert.CodeAsync(response, Ct));
    }

    [Fact]
    public async Task GetOrder_UnknownId_ReturnsNotFound()
    {
        using var alice = fixture.Factory.ClientFor("alice", OrdersApi.Shopper);

        using var response = await alice.GetAsync($"{OrdersApi.Orders}/{Guid.CreateVersion7()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
