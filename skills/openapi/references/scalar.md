# Scalar Reference

Scalar is the kit's default API documentation UI (replaces Swagger UI). Install with `dotnet add package Scalar.AspNetCore`. It reads the document served by `MapOpenApi()`, so everything in the document (security schemes, servers, versions) comes from the OpenAPI setup in `SKILL.md`, not from Scalar.

## Rules

1. **Development only by default.** Docs expose your API surface. If partners need them in production, add `.RequireAuthorization("ApiDocs")` to both `MapOpenApi()` and `MapScalarApiReference()`.
2. **Leave the proxy off for sensitive APIs.** Scalar.AspNetCore 3.x sends "Try It" requests straight from the browser. `WithProxy(url)` routes them, auth headers included, through that server, so never set it for a sensitive API.
3. **Security schemes come from the OpenAPI document.** `AddPreferredSecuritySchemes` and the auth prefill do nothing unless a document transformer registered the scheme (see the Bearer transformer in `SKILL.md`).
4. **Never prefill real credentials.** Prefill values are visible in the browser. Use dev-only test tokens, inside an `IsDevelopment()` block.

## Basic Setup

```csharp
using Scalar.AspNetCore;

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();  // UI at /scalar/v1
}
```

## Customized Configuration

```csharp
app.MapScalarApiReference(options =>
{
    options
        .WithTitle("Checkout API")
        .WithTheme(ScalarTheme.Mars)
        .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient)
        .AddPreferredSecuritySchemes("Bearer");
});
```

Themes: `Default`, `Moon`, `Purple`, `BluePlanet`, `Saturn`, `Mars`, `DeepSpace`, `Kepler`, `Solarized`, `Laserwave`. `options.ForceDarkMode()` pins dark mode; `options.WithClassicLayout()` gives a Swagger-like layout.

## Authentication Prefill (Development Only)

```csharp
if (app.Environment.IsDevelopment())
{
    app.MapScalarApiReference(options =>
    {
        options
            .AddPreferredSecuritySchemes("Bearer")
            .AddHttpAuthentication("Bearer", auth => auth.Token = "dev-only-test-token");

        // API key (scheme name = the name registered in the OpenAPI document)
        options.AddApiKeyAuthentication("ApiKey", apiKey => apiKey.Value = "dev-api-key");

        // OAuth2 authorization code flow
        options.AddAuthorizationCodeFlow("OAuth2", flow =>
        {
            flow.ClientId = "your-client-id";
            flow.SelectedScopes = ["openid", "profile"];
        });
    });
}
```

## Multiple Documents and Route Prefix

```csharp
builder.Services.AddOpenApi("v1");
builder.Services.AddOpenApi("v2-beta");

app.MapOpenApi();
app.MapScalarApiReference();   // /scalar/v1 and /scalar/v2-beta, detected automatically

// Or choose names and the default explicitly
app.MapScalarApiReference(options => options
    .AddDocument("v1", "Production API")
    .AddDocument("v2-beta", "Beta API", isDefault: true));

// Custom prefix (default is /scalar/{documentName})
app.MapScalarApiReference("/api-docs");   // /api-docs/v1
```

For versioned APIs, the document names come from the `Asp.Versioning` group names (see `minimal-api`'s `references/api-versioning.md`).

## Anti-patterns

### Exposing Scalar Without a Guard

```csharp
// BAD: anyone can read your API structure
app.MapOpenApi();
app.MapScalarApiReference();

// GOOD: development only
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// GOOD: production behind a policy
app.MapOpenApi().RequireAuthorization("ApiDocs");
app.MapScalarApiReference().RequireAuthorization("ApiDocs");
```

### Prefilling Real Credentials

```csharp
// BAD: a real token ends up in every browser that opens the docs
options.AddHttpAuthentication("Bearer", auth => auth.Token = "eyJhbG...production-token");

// GOOD: a dev-only token inside IsDevelopment()
options.AddHttpAuthentication("Bearer", auth => auth.Token = "dev-only-test-token");
```

### Preferred Scheme Without a Security Scheme in the Document

```csharp
// BAD: the document has no security schemes, so AddPreferredSecuritySchemes does nothing
builder.Services.AddOpenApi();
app.MapScalarApiReference(o => o.AddPreferredSecuritySchemes("Bearer"));

// GOOD: register the transformer first
builder.Services.AddOpenApi(o => o.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
app.MapScalarApiReference(o => o.AddPreferredSecuritySchemes("Bearer"));
```

### Routing Try It Through a Proxy for Sensitive APIs

```csharp
// BAD: auth headers flow through a third-party server
app.MapScalarApiReference(o => o.WithProxy("https://proxy.scalar.com"));

// GOOD: no proxy (the default), requests go straight from the browser
app.MapScalarApiReference();
```

## Decision Guide

| Scenario | Recommendation |
|----------|---------------|
| Documentation UI | `MapScalarApiReference()` next to `MapOpenApi()`, behind `IsDevelopment()` |
| Production docs for partners | `.RequireAuthorization("ApiDocs")` on both maps |
| Auth testing in dev | `AddHttpAuthentication()` with test tokens |
| Several API versions | One `AddOpenApi("<name>")` per version; Scalar lists them |
| Sensitive API | Leave the proxy unset (the default) |
| Swagger-like look / dark mode | `.WithClassicLayout()` / `.ForceDarkMode()` |
| Custom route | `MapScalarApiReference("/api-docs")` |
