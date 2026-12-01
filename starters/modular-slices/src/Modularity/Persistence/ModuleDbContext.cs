using System.Linq.Expressions;
using ModularSlices.Modularity.Events;

namespace ModularSlices.Modularity.Persistence;

/// <summary>
/// One database, one schema per module. The schema comes from the context name (OrdersDbContext owns
/// "orders"), so nobody picks it by hand. Every module context also carries its outbox and inbox tables.
/// </summary>
public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options)
{
    public const string ArchiveFilter = "archive";

    public string Schema => SchemaFor(GetType());

    public static string SchemaFor(Type contextType)
    {
        ArgumentNullException.ThrowIfNull(contextType);
        return contextType.Name.EndsWith("DbContext", StringComparison.Ordinal)
            ? ToSnakeCase(contextType.Name[..^"DbContext".Length])
            : throw new InvalidOperationException($"{contextType.Name} must be named <Module>DbContext.");
    }

    /// <summary>Configure the module's entities here. The base sets the schema and shared rules.</summary>
    protected abstract void ConfigureModel(ModelBuilder modelBuilder);

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        ConfigureModel(modelBuilder);
        OutboxTables.Configure(modelBuilder);

        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(e => !e.IsOwned()))
        {
            var type = entity.ClrType;
            if (typeof(IVersioned).IsAssignableFrom(type))
                modelBuilder.Entity(type).Property(nameof(IVersioned.Version)).IsRowVersion(); // xmin on PostgreSQL

            // Named filters (EF Core 10): a "show archived" query lifts only this one with
            // IgnoreQueryFilters([ModuleDbContext.ArchiveFilter]); any other named filter stays on.
            if (typeof(IArchivable).IsAssignableFrom(type))
                modelBuilder.Entity(type).HasQueryFilter(ArchiveFilter, Filter(type, e =>
                    Expression.Not(Expression.Property(e, nameof(IArchivable.Archived)))));
        }
    }

    private static LambdaExpression Filter(Type type, Func<ParameterExpression, Expression> body)
    {
        var e = Expression.Parameter(type, "e");
        return Expression.Lambda(body(e), e);
    }

    private static string ToSnakeCase(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
