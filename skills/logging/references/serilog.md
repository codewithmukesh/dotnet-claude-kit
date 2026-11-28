# Serilog Reference

Deep configuration for the **logging** skill. Packages: `Serilog.AspNetCore`, plus the sinks and enrichers you use (`Serilog.Sinks.Seq`, `Serilog.Sinks.File`, `Serilog.Sinks.OpenTelemetry`, `Serilog.Enrichers.Environment`, `Serilog.Expressions`). Add each with `dotnet add package` so you get the latest stable version.

## Two-Stage Bootstrap

```csharp
using Serilog;
using Serilog.Events;

// Stage 1: bootstrap logger, captures startup errors before DI exists
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting application");

    var builder = WebApplication.CreateBuilder(args);

    // Stage 2: full logger with configuration and DI
    builder.Services.AddSerilog((services, lc) => lc
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithMachineName()
        .Enrich.WithEnvironmentName()
        .Enrich.WithProperty("Application", "MyApp.Api"));

    var app = builder.Build();
    app.UseSerilogRequestLogging();
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    await Log.CloseAndFlushAsync();
}
```

`AddSerilog()` is the modern API; do not use `builder.Host.UseSerilog()`. A `HostAbortedException` thrown by EF Core design-time tooling is expected; do not log it as Fatal if you run `dotnet ef` against this host.

## appsettings.json

```json
{
  "Serilog": {
    "MinimumLevel": {
      "Default": "Warning",
      "Override": {
        "MyApp": "Information",
        "Microsoft.Hosting.Lifetime": "Information",
        "Microsoft.EntityFrameworkCore.Database.Command": "Warning"
      }
    },
    "WriteTo": [
      {
        "Name": "Console",
        "Args": {
          "outputTemplate": "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"
        }
      },
      {
        "Name": "File",
        "Args": {
          "path": "logs/app-.log",
          "rollingInterval": "Day",
          "retainedFileCountLimit": 30,
          "fileSizeLimitBytes": 104857600,
          "rollOnFileSizeLimit": true
        }
      },
      { "Name": "Seq", "Args": { "serverUrl": "http://localhost:5341" } }
    ],
    "Enrich": ["FromLogContext", "WithMachineName", "WithEnvironmentName"],
    "Destructure": [
      { "Name": "ToMaximumDepth", "Args": { "maximumDestructuringDepth": 4 } },
      { "Name": "ToMaximumStringLength", "Args": { "maximumStringLength": 1024 } },
      { "Name": "ToMaximumCollectionCount", "Args": { "maximumCollectionCount": 10 } }
    ]
  }
}
```

Override keys are namespace prefixes matched against `SourceContext`; the most specific prefix wins. Use `appsettings.Development.json` to lower `Default` to `Information` or `Debug` locally. Never put sink API keys in appsettings; use user-secrets or environment variables (`Serilog__WriteTo__2__Args__apiKey`).

Console and file sinks write to the container's stdout or a disk. In containers, log to Console only and let the platform collect it; rolling files inside a container are lost with it.

## Request Logging

`UseSerilogRequestLogging()` replaces the several per-request events ASP.NET Core emits with one summary event. Place it after `UseExceptionHandler()` and before endpoints, so it sees the final status code.

```csharp
using System.Security.Claims;

app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";

    options.GetLevel = (httpContext, elapsed, ex) =>
        ex is not null || httpContext.Response.StatusCode >= 500
            ? LogEventLevel.Error
            : httpContext.Request.Path.StartsWithSegments("/health")
                ? LogEventLevel.Verbose        // drop probe noise
                : LogEventLevel.Information;

    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);
        diagnosticContext.Set("UserId",
            httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous");
    };
});
```

A user ID is acceptable at Information; email, name, IP address, and tokens are not.

## Destructuring

```csharp
logger.LogInformation("Order {OrderId} total {Total:C}", orderId, total);   // scalar
logger.LogInformation("Processing {@SensorInput}", sensorInput);            // @ keeps structure
logger.LogInformation("Received {$Data}", data);                            // $ forces ToString()
```

Cap graph size, or a large object logged with `@` produces enormous events:

```csharp
.Destructure.ToMaximumDepth(4)
.Destructure.ToMaximumStringLength(1024)
.Destructure.ToMaximumCollectionCount(10)
.Destructure.ByTransforming<HttpRequest>(r => new { r.Method, Path = r.Path.Value })
```

Never destructure types that hold secrets or PII. Use `Destructure.ByTransforming` to project only safe fields, or `[NotLogged]` via `Destructurama.Attributed`.

## LogContext (Scoped Properties)

```csharp
using (LogContext.PushProperty("TenantId", tenantId))
using (LogContext.PushProperty("OrderId", orderId))
{
    logger.LogInformation("Processing order");   // both properties attached
}
```

Requires `.Enrich.FromLogContext()`. Dispose the scope; it is async-flow aware, so it follows `await`.

## OpenTelemetry (OTLP) Sink

Exports log events straight to any OTLP backend without the OpenTelemetry SDK:

```csharp
using Serilog.Sinks.OpenTelemetry;

.WriteTo.OpenTelemetry(options =>
{
    options.Endpoint = "http://localhost:4317";
    options.Protocol = OtlpProtocol.Grpc;
    options.ResourceAttributes = new Dictionary<string, object>
    {
        ["service.name"] = "MyApp.Api",
        ["deployment.environment"] = "production"
    };
})
```

If you already run the OpenTelemetry SDK for traces and metrics (see **opentelemetry**), prefer its logging pipeline for a single exporter configuration, or keep this sink and set the same `service.name` so signals correlate. Events written inside an `Activity` carry `TraceId` and `SpanId` automatically, which links logs to traces.

## Serilog.Expressions

```csharp
// Exclude health check noise
.Filter.ByExcluding("RequestPath like '/health%'")

// Route errors to a separate file
.WriteTo.Conditional("@l = 'Error'",
    wt => wt.File("logs/errors-.log", rollingInterval: RollingInterval.Day))
```

Expression strings can also live in appsettings through `Filter` with `ByExcluding` and an `expression` argument.

## Sinks Guide

| Need | Sink or approach |
|------|------------------|
| Local development search | Seq (`Serilog.Sinks.Seq`) or the Aspire dashboard |
| Container production | Console to stdout; the platform ships it |
| Vendor-neutral backend | `Serilog.Sinks.OpenTelemetry` |
| Elasticsearch | `Elastic.Serilog.Sinks` (writes ECS documents to data streams) |
| Local rolling file | `Serilog.Sinks.File` with `rollingInterval` and `retainedFileCountLimit` |
| Must-not-lose audit trail | `AuditTo` (synchronous; exceptions propagate to the caller) |
| High throughput | Wrap slow sinks with `Serilog.Sinks.Async` |

## Anti-patterns

### The Deprecated Elasticsearch Sink

```csharp
// BAD: the Serilog.Sinks.Elasticsearch PACKAGE is deprecated
.WriteTo.Elasticsearch("http://localhost:9200")

// GOOD: same method name from the official Elastic.Serilog.Sinks package
// (using Elastic.Serilog.Sinks; using Elastic.Ingest.Elasticsearch.DataStreams;)
.WriteTo.Elasticsearch([new Uri("https://elastic.example.com:9200")], opts =>
    opts.DataStream = new DataStreamName("logs", "myapp"))
```

### Unbounded Destructuring

```csharp
// BAD: serializes the whole request object graph
logger.LogInformation("Request: {@Request}", httpContext.Request);

// GOOD: log the few fields you need
logger.LogInformation("Request {Method} {Path}", request.Method, request.Path.Value);
```

### Configuration in Code Only

```csharp
// BAD: a level change needs a rebuild and redeploy
.MinimumLevel.Debug()

// GOOD: ReadFrom.Configuration, so ops can change levels per environment
.ReadFrom.Configuration(builder.Configuration)
```

### Verbose Levels in Production

```json
// BAD: Debug in production floods storage and may leak payloads
{ "Serilog": { "MinimumLevel": { "Default": "Debug" } } }

// GOOD: Warning default, Information only for your own namespaces
{ "Serilog": { "MinimumLevel": { "Default": "Warning", "Override": { "MyApp": "Information" } } } }
```

## Decision Guide

| Scenario | Recommendation |
|----------|---------------|
| Startup failures lost | Two-stage bootstrap with `CreateBootstrapLogger()` |
| Change levels without redeploy | `ReadFrom.Configuration` plus appsettings overrides |
| Per-request summary | `UseSerilogRequestLogging()` |
| Property on every event in a scope | `LogContext.PushProperty()` plus `Enrich.FromLogContext()` |
| Drop health probe noise | `GetLevel` returning Verbose, or `Filter.ByExcluding` |
| Large object in a log | `{@Obj}` with destructuring limits or `ByTransforming` |
| Link logs to traces | Log inside an `Activity`; `TraceId` is added automatically |
