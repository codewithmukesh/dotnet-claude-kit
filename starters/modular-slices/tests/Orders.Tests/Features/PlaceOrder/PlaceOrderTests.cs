using Microsoft.Extensions.DependencyInjection;
using ModularSlices.Modularity.Events;
using ModularSlices.Modules.Orders;
using ModularSlices.Modules.Orders.Features.Common;
using ModularSlices.Modules.Orders.Features.PlaceOrder;
using Npgsql;

namespace ModularSlices.Orders.Tests.Features.PlaceOrder;

public sealed class PlaceOrderTests(ApiFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PlaceOrder_ProductInStock_ReturnsCreatedOrderForCaller()
    {
        using var client = fixture.Factory.ClientFor("alice", [.. OrdersApi.Shopper, CatalogApi.Manage]);
        var product = await CatalogApi.AddProductAsync(client, "Desk lamp", 40m, stock: 10, Ct);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(product.Id, 2), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<OrderResponse>(Ct);
        Assert.Equal(80m, order!.Total);
        Assert.Equal(ApiFactory.Now, order.PlacedAt);
    }

    [Fact]
    public async Task PlaceOrder_WithoutManagePermission_ReturnsForbidden()
    {
        using var client = fixture.Factory.ClientFor("alice", OrdersPermissions.View);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(Guid.CreateVersion7(), 1), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PlaceOrder_NotSignedIn_ReturnsUnauthorized()
    {
        using var client = fixture.Factory.AnonymousClient();

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(Guid.CreateVersion7(), 1), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PlaceOrder_ZeroQuantity_ReturnsValidationProblem()
    {
        using var client = fixture.Factory.ClientFor("alice", OrdersApi.Shopper);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(Guid.CreateVersion7(), 0), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetailsDto>(Ct);
        Assert.Equal("validation-failed", problem!.Code);
        Assert.Contains("quantity", problem.Errors.Keys);
    }

    [Fact]
    public async Task PlaceOrder_UnknownProduct_ReturnsRuleBroken()
    {
        using var client = fixture.Factory.ClientFor("alice", OrdersApi.Shopper);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(Guid.CreateVersion7(), 1), Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("orders.product-not-found", await ProblemAssert.CodeAsync(response, Ct));
    }

    [Fact]
    public async Task PlaceOrder_MoreThanAvailable_ReturnsOutOfStock()
    {
        using var client = fixture.Factory.ClientFor("alice", [.. OrdersApi.Shopper, CatalogApi.Manage]);
        var product = await CatalogApi.AddProductAsync(client, "Desk lamp", 40m, stock: 1, Ct);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(product.Id, 2), Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("orders.out-of-stock", await ProblemAssert.CodeAsync(response, Ct));
    }

    [Fact]
    public async Task PlaceOrder_EventDelivered_ReservesStockInCatalog()
    {
        using var client = fixture.Factory.ClientFor("alice", [.. OrdersApi.Shopper, CatalogApi.Manage]);
        var product = await CatalogApi.AddProductAsync(client, "Notebook", 5m, stock: 10, Ct);
        await OrdersApi.PlaceAsync(client, product.Id, 3, Ct);

        await Dispatcher.DispatchPendingAsync(Ct);

        Assert.Equal(7, (await CatalogApi.GetProductAsync(client, product.Id, Ct)).Available);
    }

    [Fact]
    public async Task PlaceOrder_EventRedelivered_ReservesStockOnce()
    {
        using var client = fixture.Factory.ClientFor("alice", [.. OrdersApi.Shopper, CatalogApi.Manage]);
        var product = await CatalogApi.AddProductAsync(client, "Notebook", 5m, stock: 10, Ct);
        await OrdersApi.PlaceAsync(client, product.Id, 3, Ct);
        await Dispatcher.DispatchPendingAsync(Ct);

        await MarkOrdersOutboxPendingAsync();   // simulate a worker that crashed after delivering
        await Dispatcher.DispatchPendingAsync(Ct);

        Assert.Equal(7, (await CatalogApi.GetProductAsync(client, product.Id, Ct)).Available);
    }

    private IOutboxDispatcher Dispatcher => fixture.Factory.Services.GetRequiredService<IOutboxDispatcher>();

    private async Task MarkOrdersOutboxPendingAsync()
    {
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand("UPDATE orders.outbox_messages SET processed_at = NULL", connection);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Ct));
    }

    private sealed record HttpValidationProblemDetailsDto(string Code, Dictionary<string, string[]> Errors);
}
