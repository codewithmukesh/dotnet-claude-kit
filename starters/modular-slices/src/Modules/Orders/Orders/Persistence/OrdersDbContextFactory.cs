using Microsoft.EntityFrameworkCore.Design;

namespace ModularSlices.Modules.Orders.Persistence;

/// <summary>
/// Used only by "dotnet ef migrations add" at design time. The connection string is never opened;
/// the hosts read the real one from the "app" connection string.
/// </summary>
internal sealed class OrdersDbContextFactory : IDesignTimeDbContextFactory<OrdersDbContext>
{
    public OrdersDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<OrdersDbContext>()
            .UseNpgsql("Host=localhost;Database=design_time", npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations", ModuleDbContext.SchemaFor(typeof(OrdersDbContext))))
            .UseSnakeCaseNamingConvention()
            .Options);
}
