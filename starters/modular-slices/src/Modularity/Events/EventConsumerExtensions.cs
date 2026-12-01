using ModularSlices.Modularity.Persistence;

namespace ModularSlices.Modularity.Events;

public static class EventConsumerExtensions
{
    /// <summary>Subscribes <typeparamref name="TConsumer"/> to <typeparamref name="TEvent"/>; it saves through <typeparamref name="TContext"/>.</summary>
    public static IServiceCollection AddEventConsumer<TEvent, TConsumer, TContext>(this IServiceCollection services)
        where TEvent : class
        where TConsumer : class, IEventConsumer<TEvent>
        where TContext : ModuleDbContext
    {
        services.TryAddScoped<TConsumer>();
        services.AddSingleton(new ConsumerRegistration(
            typeof(TEvent), typeof(TConsumer), typeof(TContext),
            (provider, message, ct) => provider.GetRequiredService<TConsumer>().ConsumeAsync((TEvent)message, ct)));
        return services;
    }
}
