namespace ModularSlices.Modularity.Events;

/// <summary>One consumer of one event type, in the module context it saves through.</summary>
internal sealed record ConsumerRegistration(
    Type EventType, Type ConsumerType, Type ContextType,
    Func<IServiceProvider, object, CancellationToken, Task> Invoke);
