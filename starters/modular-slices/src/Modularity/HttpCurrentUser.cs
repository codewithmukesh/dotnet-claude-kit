using System.Security.Claims;

namespace ModularSlices.Modularity;

/// <summary>Reads the user from the request. Outside a request (the Worker) there is no user, so <see cref="Id"/> throws.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string Id =>
        accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("There is no signed-in user in this scope.");
}
