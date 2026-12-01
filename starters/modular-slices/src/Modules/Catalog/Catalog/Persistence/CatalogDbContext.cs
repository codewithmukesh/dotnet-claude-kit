using ModularSlices.Modules.Catalog.Domain;

namespace ModularSlices.Modules.Catalog.Persistence;

/// <summary>Catalog's tables, in the "catalog" schema.</summary>
internal sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : ModuleDbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Product>(product =>
        {
            product.Property(p => p.Name).HasMaxLength(200);
            product.Property(p => p.Price).HasPrecision(18, 2);
            product.Ignore(p => p.Available);
        });
}
