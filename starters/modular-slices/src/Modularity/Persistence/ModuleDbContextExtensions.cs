namespace ModularSlices.Modularity.Persistence;

public static class ModuleDbContextExtensions
{
    /// <summary>
    /// Registers a module context on the shared "app" database. Each module keeps its migration
    /// history in its own schema, so modules migrate independently.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services)
        where TContext : ModuleDbContext
    {
        var schema = ModuleDbContext.SchemaFor(typeof(TContext));
        services.AddSingleton(new ModuleContext(typeof(TContext)));
        services.AddDbContext<TContext>((provider, options) =>
        {
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("app");
            options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations", schema))
                   .UseSnakeCaseNamingConvention();
        });
        return services;
    }
}
