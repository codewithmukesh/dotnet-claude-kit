namespace ModularSlices.Modularity.Events;

public static class OutboxExtensions
{
    /// <summary>Every host can publish. Only the Worker host delivers.</summary>
    internal static IServiceCollection AddOutbox(this IServiceCollection services)
    {
        services.AddOptions<OutboxOptions>().BindConfiguration("Outbox");
        services.TryAddSingleton<IOutboxDispatcher, OutboxDispatcher>();
        return services;
    }

    public static IServiceCollection AddOutboxWorker(this IServiceCollection services) =>
        services.AddHostedService<OutboxWorker>();
}
