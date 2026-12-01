using Microsoft.Extensions.DependencyInjection;
using ModularSlices.Modularity.Events;
using ModularSlices.Modules.Orders.Features.Common;

namespace ModularSlices.Orders.Tests.Features.CancelOrder;

public sealed class CancelOrderTests(ApiFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CancelOrder_OwnOrder_CancelsAndReleasesStock()
    {
        using var alice = fixture.Factory.ClientFor("alice", [.. OrdersApi.Shopper, CatalogApi.Manage]);
        var product = await CatalogApi.AddProductAsync(alice, "Desk lamp", 40m, stock: 5, Ct);
        var order = await OrdersApi.PlaceAsync(alice, product.Id, 2, Ct);
        await DispatchAsync();

        using var response = await alice.PostAsync($"{OrdersApi.Orders}/{order.Id}/cancel", null, Ct);
        await DispatchAsync();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cancelled = await alice.GetFromJsonAsync<OrderResponse>($"{OrdersApi.Orders}/{order.Id}", Ct);
        Assert.Equal(ApiFactory.Now, cancelled!.CancelledAt);
        Assert.Equal(5, (await CatalogApi.GetProductAsync(alice, product.Id, Ct)).Available);
    }

    [Fact]
    public async Task CancelOrder_AnotherUsersOrder_ReturnsNotFoundAndLeavesOrderUnchanged()
    {
        using var alice = fixture.Factory.ClientFor("alice", [.. OrdersApi.Shopper, CatalogApi.Manage]);
        using var bob = fixture.Factory.ClientFor("bob", OrdersApi.Shopper);
        var product = await CatalogApi.AddProductAsync(alice, "Desk lamp", 40m, stock: 5, Ct);
        var alicesOrder = await OrdersApi.PlaceAsync(alice, product.Id, 1, Ct);

        using var response = await bob.PostAsync($"{OrdersApi.Orders}/{alicesOrder.Id}/cancel", null, Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var unchanged = await alice.GetFromJsonAsync<OrderResponse>($"{OrdersApi.Orders}/{alicesOrder.Id}", Ct);
        Assert.Null(unchanged!.CancelledAt);
    }

    [Fact]
    public async Task CancelOrder_AlreadyCancelled_ReturnsConflict()
    {
        using var alice = fixture.Factory.ClientFor("alice", [.. OrdersApi.Shopper, CatalogApi.Manage]);
        var product = await CatalogApi.AddProductAsync(alice, "Desk lamp", 40m, stock: 5, Ct);
        var order = await OrdersApi.PlaceAsync(alice, product.Id, 1, Ct);
        using var first = await alice.PostAsync($"{OrdersApi.Orders}/{order.Id}/cancel", null, Ct);

        using var second = await alice.PostAsync($"{OrdersApi.Orders}/{order.Id}/cancel", null, Ct);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("orders.already-cancelled", await ProblemAssert.CodeAsync(second, Ct));
    }

    private Task<int> DispatchAsync() =>
        fixture.Factory.Services.GetRequiredService<IOutboxDispatcher>().DispatchPendingAsync(Ct);
}
