using ModularSlices.Modules.Orders.Domain;

namespace ModularSlices.Modules.Orders.Persistence;

/// <summary>Orders' tables, in the "orders" schema.</summary>
internal sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : ModuleDbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Order>(order =>
        {
            order.Property(o => o.OwnerId).HasMaxLength(200);
            order.Property(o => o.Total).HasPrecision(18, 2);
            order.HasIndex(o => o.OwnerId);   // every read is scoped to the owner
            order.Ignore(o => o.IsCancelled);
        });
}
