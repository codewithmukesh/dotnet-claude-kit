// Hand-written stubs for the free variables and domain types the content's
// snippets assume. Keep them minimal; add to them when a curated sample needs
// another name. Kit building blocks (IEndpoint, Problems, ...) are NOT stubbed
// here: they are compiled from skills/modular-slices/references/building-blocks.md.
namespace Samples;

public sealed class Order
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; } = "";
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public DateTimeOffset PlacedAt { get; set; }
    public bool IsCancelled { get; private set; }
    public List<OrderLine> Lines { get; } = [];

    public void Cancel() => IsCancelled = true;
}

public sealed class OrderLine
{
    public Guid Id { get; set; }
}

public sealed record OrderSummary(Guid Id, decimal Total);

public sealed record PlaceOrderRequest(Guid ProductId, int Quantity);

public sealed record OrderResponse(Guid Id, Guid ProductId, int Quantity, decimal Total, DateTimeOffset PlacedAt)
{
    internal static OrderResponse From(Order order) => new(order.Id, order.ProductId, order.Quantity, order.Total, order.PlacedAt);
}

public static class OrdersPermissions
{
    public const string Manage = "orders.manage";
}

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
}

public class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : MyApp.Modularity.Persistence.ModuleDbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
    }
}

public interface ITenantContext
{
    Guid TenantId { get; }
}

public interface ICatalog
{
    Task<CatalogProduct?> FindProductAsync(Guid productId, CancellationToken ct);
}

public sealed record CatalogProduct(Guid Id, decimal Price);

public interface IOrders;

public sealed class OrdersService : IOrders;

public sealed record PaymentReceived(Guid OrderId);

public sealed class MarkOrderPaid : IEventConsumer<PaymentReceived>
{
    public Task ConsumeAsync(PaymentReceived message, CancellationToken ct) => Task.CompletedTask;
}

public sealed record InvoiceResponse(Guid Id);

public sealed class ApiFixture
{
    public WebApplicationFactory<Program> Factory { get; } = null!;
}

public sealed class PlaceOrderHandler : IHandler
{
    public Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(PlaceOrderRequest request, CancellationToken ct) =>
        throw new NotImplementedException();
}

/// <summary>Base class for generated sample classes: the ambient names snippets use without declaring them.</summary>
public abstract class Ambient
{
    protected OrdersDbContext db = null!;
    protected WebApplicationBuilder builder = null!;
    protected WebApplication app = null!;
    protected IServiceCollection services = null!;
    protected IConfiguration configuration = null!;
    protected TimeProvider clock = TimeProvider.System;
    protected Guid id;
    protected CancellationToken ct;
    protected string[] args = [];
    protected HttpClient client = null!;
    protected Guid productId;
    protected ApiFixture fixture = null!;
    protected Order order = null!;
    protected PlaceOrderRequest request = null!;
    protected IEndpointRouteBuilder endpoints = null!;
    protected Samples.resource_authorization.ICurrentUser user = null!;   // compiled from skills/resource-authorization
}
