using Microsoft.AspNetCore.Builder;

namespace ModularSlices.Modularity;

/// <summary>
/// Each endpoint declares the permission it needs, such as "orders.manage". The token (or a claims
/// transformation) carries the user's permissions as "permission" claims.
/// </summary>
public static class PermissionExtensions
{
    public const string ClaimType = "permission";

    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy.RequireClaim(ClaimType, permission));
}
