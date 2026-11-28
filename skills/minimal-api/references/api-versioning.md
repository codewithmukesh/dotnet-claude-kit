# API Versioning Reference

Versioning for minimal APIs with the `Asp.Versioning` library. Install with `dotnet add package Asp.Versioning.Http` and `dotnet add package Asp.Versioning.Mvc.ApiExplorer` (the explorer package feeds OpenAPI group names).

## Principles

1. **Version from day one.** Adding versioning later breaks every existing client URL. Start at v1 even if v2 is far off. The kit's `MapModules()` already mounts everything under `/api/v1`.
2. **URL segment versioning is the default.** `/api/v1/orders` is the most discoverable and cache-friendly. Use a header reader only for internal service-to-service APIs.
3. **Never break an existing version.** A breaking change means a new version, with the old one marked deprecated and a sunset date.
4. **Version the API, not single endpoints.** Every endpoint in a version shares the version number. Adding an optional field is not breaking and needs no new version.

## Setup

```csharp
using Asp.Versioning;

builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;                       // api-supported-versions headers
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
});
```

## Versions with IEndpoint

With one `IEndpoint` per feature, a version is a set of features, not a second endpoint class per resource. Two changes to the discovery code make it work:

1. Mount the top-level group at `/api/v{version:apiVersion}` instead of the fixed `/api/v1`, and attach the version set once (all versions the API supports, with deprecated ones flagged).
2. Each feature maps itself to the version(s) it serves with `MapToApiVersion`.

```csharp
// In the discovery extension (MapModules / MapEndpoints), once
var versions = app.NewApiVersionSet()
    .HasDeprecatedApiVersion(new ApiVersion(1, 0))
    .HasApiVersion(new ApiVersion(2, 0))
    .ReportApiVersions()
    .Build();

var api = app.MapGroup("/api/v{version:apiVersion}")
    .WithApiVersionSet(versions)
    .AddEndpointFilterFactory(RequestValidation.Create)
    .ProducesValidationProblem();
```

```csharp
// Features/GetOrder/GetOrderEndpoint.cs: v1 shape
internal sealed class GetOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/{id:guid}", HandleAsync)
            .MapToApiVersion(1, 0)
            .WithName("GetOrder");

    private static Task<Results<Ok<OrderResponse>, ProblemHttpResult>> HandleAsync(
        Guid id, GetOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(id, ct);
}

// Features/GetOrderV2/GetOrderV2Endpoint.cs: same route, new response shape
internal sealed class GetOrderV2Endpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/{id:guid}", HandleAsync)
            .MapToApiVersion(2, 0)
            .WithName("GetOrderV2");

    private static Task<Results<Ok<OrderResponseV2>, ProblemHttpResult>> HandleAsync(
        Guid id, GetOrderV2Handler handler, CancellationToken ct) =>
        handler.HandleAsync(id, ct);
}
```

Features that do not change between versions can call `.MapToApiVersion(1, 0).MapToApiVersion(2, 0)` (or use `IsApiVersionNeutral()` for health-style endpoints). Keep v1 and v2 handlers separate so old response shapes cannot change by accident.

If the module route group builder in your project is fixed to `/api/v1`, change it in the shared `Modularity` project, not per module.

## Other Readers

```csharp
// Header versioning: client sends X-Api-Version: 2.0
options.ApiVersionReader = new HeaderApiVersionReader("X-Api-Version");

// Several readers at once (URL wins for browsers, header for service clients)
options.ApiVersionReader = ApiVersionReader.Combine(
    new UrlSegmentApiVersionReader(),
    new HeaderApiVersionReader("X-Api-Version"));
```

## Deprecation

`HasDeprecatedApiVersion(1, 0)` on the version set adds `api-deprecated-versions: 1.0` to responses. Pair it with a sunset date (for example a `Sunset` response header added by a small middleware or filter) and a documented migration path. Remove the version only after traffic for it is gone.

## OpenAPI

One document per version: register `AddOpenApi("v1")` and `AddOpenApi("v2")` and give each endpoint's group name from the explorer (`GroupNameFormat`). Scalar lists each document; see `openapi` and its `references/scalar.md`.

## Anti-patterns

### Versioning Single Endpoints

```csharp
// BAD: v2 for one route only, clients cannot tell what v2 contains
app.MapGet("/api/v1/orders", ListOrdersV1);
app.MapGet("/api/v2/orders/{id}", GetOrderV2);

// GOOD: version set on the group; features opt in with MapToApiVersion
var api = app.MapGroup("/api/v{version:apiVersion}").WithApiVersionSet(versions);
endpoints.MapGet("/{id:guid}", HandleAsync).MapToApiVersion(2, 0);
```

### Query String Versioning as the Default

```csharp
// BAD for public REST APIs: version hidden in the query, poor cache keys
GET /api/orders?api-version=2.0

// GOOD: version in the path
GET /api/v2/orders
```

### Breaking a Published Version

```csharp
// BAD: renaming a field in OrderResponse that v1 clients already read
public sealed record OrderResponse(Guid Id, decimal GrandTotal);   // was Total

// GOOD: leave v1 alone, add the new shape under v2
public sealed record OrderResponseV2(Guid Id, decimal GrandTotal);
```

## Decision Guide

| Scenario | Recommendation |
|----------|---------------|
| New public API | URL segment versioning from day one |
| Internal service-to-service API | Header versioning (cleaner URLs) |
| Breaking response or contract change | New version, new feature endpoint and handler |
| New optional field | Same version |
| Unchanged feature across versions | `MapToApiVersion` for each version it serves |
| Retiring a version | Deprecate, announce a sunset date, document migration, then remove |
| Docs per version | One `AddOpenApi` document per version |
