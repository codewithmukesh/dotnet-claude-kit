namespace ModularSlices.Modularity.Errors;

/// <summary>
/// The stable "code" extension on every ProblemDetails. General codes come from the status;
/// business codes are &lt;module&gt;.&lt;reason&gt;, such as "orders.already-cancelled".
/// </summary>
public static class ErrorCodes
{
    public const string ValidationFailed = "validation-failed";
    public const string Unauthenticated = "unauthenticated";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not-found";
    public const string Conflict = "conflict";
    public const string StaleVersion = "stale-version";
    public const string RuleBroken = "rule-broken";
    public const string TooManyRequests = "too-many-requests";
    public const string ServerError = "server-error";

    public static string ForStatus(int status) => status switch
    {
        400 => ValidationFailed,
        401 => Unauthenticated,
        403 => Forbidden,
        404 => NotFound,
        409 => Conflict,
        422 => RuleBroken,
        429 => TooManyRequests,
        >= 500 => ServerError,
        _ => "bad-request",
    };
}
