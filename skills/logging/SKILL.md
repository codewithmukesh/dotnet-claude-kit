---
name: logging
description: >
  Logging and observability glue for .NET 10: ILogger with message templates and
  [LoggerMessage] source generation as the API, Serilog as the recommended
  provider and sink library, plus health check endpoints, correlation IDs, and
  log-level strategy. Use for "logging", "ILogger", "Serilog", "structured
  logging", "message template", "LoggerMessage", "log enrichment", "Seq",
  "LogContext", "UseSerilogRequestLogging", "log sink", "rolling file",
  "correlation ID", "health checks", "liveness", "readiness", "log levels", or
  "observability setup". Deep Serilog configuration is in references/serilog.md.
  Do NOT use for distributed traces, metrics, or OTLP SDK setup (use
  opentelemetry), or for retry and circuit-breaker policies (use resilience).
---

# Logging & Observability

## Core Principles

1. **`ILogger<T>` is the API, Serilog is the provider** — Application code depends only on `Microsoft.Extensions.Logging`. Serilog plugs in underneath for sinks, enrichment, and configuration. Swapping the provider never touches call sites.
2. **Structured events, never formatted strings** — `{OrderId}` in a message template creates a queryable property. String interpolation destroys that structure and allocates even when the level is off.
3. **`[LoggerMessage]` on hot paths and shared messages** — The source generator emits the delegate at compile time: no boxing, no template parsing, zero allocations when the level is disabled.
4. **Health checks answer two questions** — Liveness ("restart me?") and readiness ("send traffic?") are separate endpoints. Conflating them turns a slow database into a restart loop.
5. **One correlation ID per request** — Push it once at the pipeline edge so every log line, and every outgoing call, carries it.

Traces and metrics belong to the **opentelemetry** skill. Wire logging first (you need logs to debug the rest), then health checks, then tracing.

## Patterns

### Serilog Setup (Minimal)

```csharp
using Serilog;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();          // captures startup failures

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddSerilog((services, lc) => lc
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    var app = builder.Build();
    app.UseSerilogRequestLogging();    // one summary event per request
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();    // flush async sinks (Seq, OTLP)
}
```

Why: the bootstrap logger records failures that happen before DI is built. `AddSerilog()` (not the legacy `UseSerilog()`) lets the logger resolve services through `ReadFrom.Services`. Levels, sinks, and overrides live in `appsettings.json` so they change per environment without a redeploy. Full configuration, sinks, enrichers, destructuring, and filtering are in `references/serilog.md`.

### Message Templates and Source-Generated Logging

```csharp
// Ad-hoc: named placeholders keep the properties queryable
logger.LogInformation("Order {OrderId} placed by {CustomerId}", orderId, customerId);

// Hot paths and messages reused in several places
public static partial class OrderLogs
{
    [LoggerMessage(Level = LogLevel.Information,
        Message = "Order {OrderId} created for {CustomerId}")]
    public static partial void OrderCreated(this ILogger logger, Guid orderId, Guid customerId);
}

logger.OrderCreated(order.Id, order.CustomerId);
```

Why: the generated method checks `IsEnabled` first, so a disabled level costs one branch. A named method also gives each event a stable ID and wording, which makes alerts reliable.

### Correlation IDs

```csharp
using Serilog.Context;

internal sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    private const string Header = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[Header].FirstOrDefault()
            ?? Guid.NewGuid().ToString("N");

        context.Response.Headers[Header] = correlationId;

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }
}

// Program.cs: register early so every downstream log carries the ID
app.UseMiddleware<CorrelationIdMiddleware>();
```

Why middleware: the property is pushed once and attaches to every event in the request scope, with no per-call-site plumbing. `LogContext` needs `.Enrich.FromLogContext()`. Forward the same header on outgoing `HttpClient` calls with a `DelegatingHandler` (see **httpclient-factory**). Without Serilog, `logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id })` does the same job.

### Health Checks

```csharp
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

builder.Services.AddHealthChecks()
    .AddNpgSql(builder.Configuration.GetConnectionString("Default")!,
        name: "database", tags: ["ready"])
    .AddRedis(builder.Configuration.GetConnectionString("Redis")!,
        name: "redis", tags: ["ready"]);

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false             // no dependency checks: "am I running?"
}).AllowAnonymous();

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).AllowAnonymous();
```

Why two endpoints: liveness failing means "restart me"; readiness failing means "stop sending traffic". Probes come from load balancers and orchestrators, so mark them `AllowAnonymous()` explicitly. Check package availability with `dotnet add package`, never pin versions from memory.

### Log-Level Strategy

| Level | Use for | Where enabled |
|-------|---------|---------------|
| Debug | Diagnostic detail, payload dumps | Development only |
| Information | Business events: order placed, job completed | Dev and staging; production via namespace overrides |
| Warning | Recoverable anomalies: retry fired, fallback used | Everywhere, production default |
| Error | Failed operations needing attention | Everywhere |
| Critical | App cannot continue | Everywhere |

Why Warning as the production default: framework Information noise at scale costs real money in storage and buries signals. Raise your own namespaces to Information with `MinimumLevel.Override` (see `references/serilog.md`). Use `TimeProvider`, not `DateTime.Now`, when a log message needs a timestamp you compute yourself; sinks already stamp events.

## Anti-patterns

### String Interpolation in Log Calls

```csharp
// BAD: breaks structure, allocates even when the level is disabled
logger.LogInformation($"Order {orderId} created for {customerId}");

// GOOD: message template with named parameters
logger.LogInformation("Order {OrderId} created for {CustomerId}", orderId, customerId);
```

### Logging Sensitive Data

```csharp
// BAD: credentials and PII in logs
logger.LogInformation("Login: {Email} with password {Password}", email, password);

// GOOD: identifiers only; emails, names, IPs, and tokens stay at Debug in development
logger.LogInformation("User {UserId} logged in", userId);
```

### One Endpoint for Every Probe

```csharp
// BAD: all checks run for liveness AND readiness
app.MapHealthChecks("/health");

// GOOD: separate liveness from readiness
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = c => c.Tags.Contains("ready") });
```

### Skipping CloseAndFlush

```csharp
// BAD: buffered events from async sinks are lost on exit
app.Run();

// GOOD: flush in finally (see Serilog Setup above)
finally { await Log.CloseAndFlushAsync(); }
```

### Static Serilog `Log.*` Calls in Application Code

```csharp
// BAD: hidden static dependency, bypasses DI, hard to test
Log.Information("Order {OrderId} created", orderId);

// GOOD: inject ILogger<T>; keep Log.* for Program.cs bootstrap only
public sealed class OrderService(ILogger<OrderService> logger) { }
```

## Decision Guide

| Scenario | Recommendation |
|----------|---------------|
| Application logging | `ILogger<T>` + Serilog via `AddSerilog()` and appsettings |
| Hot path or reused message | `[LoggerMessage]` source generator |
| Sinks, enrichers, destructuring, filtering | `references/serilog.md` |
| Request logging | `UseSerilogRequestLogging()` |
| Request tracing across services | Correlation ID middleware plus OpenTelemetry |
| Scoped properties (tenant, user) | `LogContext.PushProperty()` in middleware |
| Distributed tracing, metrics, OTLP | **opentelemetry** skill |
| Container health | `/health/live` and `/health/ready`, probed by the orchestrator |
| Log storage | Seq or Aspire dashboard for development; OTLP backend or Elastic for production |
| Audit trail | Serilog `AuditTo` (synchronous, failures propagate) |
