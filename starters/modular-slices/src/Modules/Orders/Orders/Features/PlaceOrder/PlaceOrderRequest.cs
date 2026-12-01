namespace ModularSlices.Modules.Orders.Features.PlaceOrder;

/// <summary>Places an order for one product. The owner comes from the token, never from the request.</summary>
public sealed record PlaceOrderRequest(Guid ProductId, int Quantity);
