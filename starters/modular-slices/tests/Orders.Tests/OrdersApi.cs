using ModularSlices.Modules.Orders;
using ModularSlices.Modules.Orders.Features.Common;
using ModularSlices.Modules.Orders.Features.PlaceOrder;

namespace ModularSlices.Orders.Tests;

/// <summary>Orders routes and "do the common thing" helpers, all through the API.</summary>
internal static class OrdersApi
{
    public const string Orders = "/api/v1/orders";

    public static readonly string[] Shopper = [OrdersPermissions.View, OrdersPermissions.Manage];

    public static async Task<OrderResponse> PlaceAsync(HttpClient client, Guid productId, int quantity, CancellationToken ct)
    {
        using var response = await client.PostAsJsonAsync(Orders, new PlaceOrderRequest(productId, quantity), ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderResponse>(ct))!;
    }
}
