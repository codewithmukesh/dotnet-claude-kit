using System.Text.RegularExpressions;

namespace ModularSlices.Modularity.Errors;

/// <summary>Expected failures as ProblemDetails results. Handlers return these; they never throw for them.</summary>
public static partial class Problems
{
    /// <summary>404. Also the answer for another user's or tenant's record: never reveal that it exists.</summary>
    public static ProblemHttpResult NotFound(string? detail = null) =>
        Create(StatusCodes.Status404NotFound, ErrorCodes.NotFound, detail);

    public static ProblemHttpResult Forbidden(string? detail = null) =>
        Create(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, detail ?? "You are not allowed to do this.");

    /// <summary>409: clashes with the current state, for example cancelling an order twice.</summary>
    public static ProblemHttpResult Conflict(string code, string detail) =>
        Create(StatusCodes.Status409Conflict, Checked(code), detail);

    /// <summary>422: well-formed request that breaks a business rule.</summary>
    public static ProblemHttpResult RuleBroken(string code, string detail) =>
        Create(StatusCodes.Status422UnprocessableEntity, Checked(code), detail);

    private static ProblemHttpResult Create(int status, string code, string? detail) =>
        TypedResults.Problem(statusCode: status, detail: detail,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    // Fails fast in development and tests when someone invents a code that does not follow the shape.
    private static string Checked(string code) =>
        ModuleKey().IsMatch(code)
            ? code
            : throw new ArgumentException($"Error code '{code}' must look like 'orders.already-cancelled'.", nameof(code));

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*\.[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex ModuleKey();
}
