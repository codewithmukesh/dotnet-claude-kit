namespace ModularSlices.Modularity.Events;

public interface IOutboxDispatcher
{
    /// <summary>Delivers every due event in every module. Tests call this directly.</summary>
    Task<int> DispatchPendingAsync(CancellationToken ct);
}
