namespace ModularSlices.Api.Security;

/// <summary>Per-partition limits, bound from the "RateLimiting" configuration section.</summary>
internal sealed class ApiRateLimitOptions
{
    /// <summary>Requests one user (or one anonymous IP) may make per window.</summary>
    public int PermitLimit { get; set; } = 100;

    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);
}
