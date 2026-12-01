using Microsoft.AspNetCore.Diagnostics;

namespace ModularSlices.Modularity.Errors;

/// <summary>The only place that catches everything. Maps a lost concurrency race to 409; the rest to 500.</summary>
public sealed partial class UnexpectedErrorHandler(IProblemDetailsService problems, ILogger<UnexpectedErrorHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code) = exception is DbUpdateConcurrencyException
            ? (StatusCodes.Status409Conflict, ErrorCodes.StaleVersion)
            : (StatusCodes.Status500InternalServerError, ErrorCodes.ServerError);

        if (status == StatusCodes.Status500InternalServerError)
            LogUnhandled(logger, exception);

        httpContext.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = { Status = status, Extensions = { ["code"] = code } },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    private static partial void LogUnhandled(ILogger logger, Exception exception);
}
