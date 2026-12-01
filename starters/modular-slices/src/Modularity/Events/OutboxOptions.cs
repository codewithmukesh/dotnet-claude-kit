namespace ModularSlices.Modularity.Events;

/// <summary>Outbox delivery settings, bound from the "Outbox" configuration section.</summary>
public sealed class OutboxOptions
{
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);
    public int MaxAttempts { get; set; } = 8;
    public int BatchSize { get; set; } = 50;
    public TimeSpan FirstRetryDelay { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(30);

    public TimeSpan RetryDelay(int attempts) =>
        TimeSpan.FromTicks(Math.Min(FirstRetryDelay.Ticks * (long)Math.Pow(2, attempts - 1), MaxRetryDelay.Ticks));
}
