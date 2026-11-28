# HttpClient Factory Reference

Typed, named and keyed clients, handler pipelines and testing. The resilience strategies themselves (retry, breaker, hedging) are in `SKILL.md`; this file covers how clients are created and wired. Packages: `dotnet add package Microsoft.Extensions.Http.Resilience` (the factory itself ships with the framework).

## Rules

1. **Never `new HttpClient()` per request.** It exhausts sockets under load and ignores DNS changes. Let `IHttpClientFactory` manage handler lifetimes.
2. **Prefer typed or keyed clients over `CreateClient("name")` strings.** In .NET 10, `.AddAsKeyed()` gives named configuration with direct injection.
3. **Never capture a typed client in a singleton.** The handler is pinned for the singleton's lifetime and never rotates. Use a keyed singleton client or `IHttpClientFactory`.
4. **Cross-cutting concerns live in `DelegatingHandler`s.** Auth tokens, correlation IDs and logging belong in the handler pipeline, not at call sites.
5. **Every external client gets a resilience handler** (`SKILL.md`), and every call passes a `CancellationToken`.

## Typed Client (Default for One Service)

```csharp
builder.Services.AddHttpClient<IPaymentGateway, PaymentGatewayClient>(client =>
{
    client.BaseAddress = new Uri("https://api.payments.example.com/");
})
.AddStandardResilienceHandler();

internal sealed class PaymentGatewayClient(HttpClient http) : IPaymentGateway
{
    public async Task<ChargeResult?> ChargeAsync(ChargeRequest request, CancellationToken ct)
    {
        var response = await http.PostAsJsonAsync("charges", request, ct);
        return response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<ChargeResult>(ct)
            : null;
    }
}
```

Typed clients are transient. Inject them into scoped or transient services (handlers, endpoints), not singletons.

## Keyed Client (Recommended in .NET 10)

Named configuration plus direct injection, no string lookup at the call site.

```csharp
builder.Services.AddHttpClient("payments", client =>
{
    client.BaseAddress = new Uri("https://api.payments.example.com/");
})
.AddAsKeyed()   // keyed scoped service; AddAsKeyed(ServiceLifetime.Singleton) for singletons
.AddStandardResilienceHandler();   // after AddAsKeyed: the resilience builder is not an IHttpClientBuilder

internal sealed class ChargeHandler([FromKeyedServices("payments")] HttpClient http) : IHandler
{
    public async Task<Results<Ok, ProblemHttpResult>> HandleAsync(ChargeRequest request, CancellationToken ct)
    {
        var response = await http.PostAsJsonAsync("charges", request, ct);
        return response.IsSuccessStatusCode
            ? TypedResults.Ok()
            : Problems.Conflict("payments.charge-failed", "The payment provider rejected the charge.");
    }
}
```

Opt every client in at once: `builder.Services.ConfigureHttpClientDefaults(b => b.AddAsKeyed());`.

## Named Client via the Factory

For code that picks the client at runtime, or singletons:

```csharp
internal sealed class GitHubService(IHttpClientFactory factory)
{
    public async Task<Repo?> GetRepoAsync(string owner, string name, CancellationToken ct)
    {
        var client = factory.CreateClient("github");
        return await client.GetFromJsonAsync<Repo>($"repos/{owner}/{name}", ct);
    }
}
```

## DelegatingHandlers

```csharp
internal sealed class AuthenticationHandler(ITokenService tokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        var token = await tokens.GetAccessTokenAsync(ct);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await base.SendAsync(request, ct);
    }
}

internal sealed class CorrelationIdHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        if (accessor.HttpContext?.Request.Headers.TryGetValue("X-Correlation-Id", out var id) is true)
            request.Headers.TryAddWithoutValidation("X-Correlation-Id", id.ToString());

        return base.SendAsync(request, ct);
    }
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<AuthenticationHandler>();
builder.Services.AddTransient<CorrelationIdHandler>();

var gateway = builder.Services.AddHttpClient<IPaymentGateway, PaymentGatewayClient>();
gateway.AddStandardResilienceHandler();                 // outermost: each retry re-runs the handlers below
gateway.AddHttpMessageHandler<CorrelationIdHandler>();
gateway.AddHttpMessageHandler<AuthenticationHandler>();
```

Order matters. Handlers run in registration order, outermost first. A resilience handler registered after the auth handler sits inside it, so every retry re-sends the same token; register it first if each attempt should fetch a fresh one. Handlers must be transient.

## SocketsHttpHandler Tuning

```csharp
builder.Services.AddHttpClient("advanced")
    .UseSocketsHttpHandler((handler, _) =>
    {
        handler.PooledConnectionLifetime = TimeSpan.FromMinutes(2);   // picks up DNS changes
        handler.PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1);
        handler.MaxConnectionsPerServer = 100;
        handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Brotli;
    });
```

## Testing

Two options, in order of preference: run against the real pipeline with a fake primary handler, or construct the client directly in a unit test.

```csharp
internal sealed class StubHandler(HttpStatusCode status, string json) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct) =>
        Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });
}

// Unit test: no DI, no resilience
var client = new HttpClient(new StubHandler(HttpStatusCode.OK, """{"id":1}"""))
{
    BaseAddress = new Uri("https://api.test/")
};
var gateway = new PaymentGatewayClient(client);

// Integration test (WebApplicationFactory): swap the primary handler, keep the pipeline
services.AddHttpClient<IPaymentGateway, PaymentGatewayClient>()
    .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(HttpStatusCode.OK, """{"id":1}"""));
```

A stub on a third-party boundary is the one place the kit's testing rules allow a fake; do not mock your own services.

## Anti-patterns

### HttpClient Per Request

```csharp
// BAD: socket exhaustion, stale DNS
using var client = new HttpClient();
return await client.GetStringAsync("https://api.example.com/data", ct);

// GOOD: typed or keyed client injected
internal sealed class DataClient(HttpClient http)
{
    public Task<string> GetAsync(CancellationToken ct) => http.GetStringAsync("data", ct);
}
```

### Typed Client in a Singleton

```csharp
// BAD: the transient HttpClient is captured once, its handler never rotates
services.AddSingleton<MySingletonService>();
services.AddHttpClient<MySingletonService>();

// GOOD: keyed singleton client (or IHttpClientFactory)
services.AddHttpClient("myservice").AddAsKeyed(ServiceLifetime.Singleton);
```

### Mutating DefaultRequestHeaders on a Shared Client

```csharp
// BAD: not thread-safe, leaks one caller's token to others
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

// GOOD: an auth DelegatingHandler, or per-request headers
using var request = new HttpRequestMessage(HttpMethod.Get, "data");
request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
await http.SendAsync(request, ct);
```

### Forgetting the CancellationToken

```csharp
// BAD: the call keeps running after the client disconnects
var order = await http.GetFromJsonAsync<Order>("orders/1");

// GOOD
var order = await http.GetFromJsonAsync<Order>("orders/1", ct);
```

### Stacking Resilience Handlers

```csharp
// BAD: two standard pipelines fight each other
client.AddStandardResilienceHandler();
client.AddStandardHedgingHandler();

// GOOD: one standard handler, or one custom AddResilienceHandler pipeline
client.AddStandardResilienceHandler();
```

## Decision Guide

| Scenario | Recommendation |
|----------|---------------|
| One service wrapping one external API | Typed client with `AddHttpClient<TInterface, TImpl>()` |
| Several clients, injected into handlers | Keyed clients with `AddAsKeyed()` |
| Singleton needs an HttpClient | Keyed singleton client or `IHttpClientFactory` |
| Choose client at runtime | `IHttpClientFactory.CreateClient("name")` |
| Auth token or correlation ID on every call | `DelegatingHandler` via `AddHttpMessageHandler` (transient) |
| Connection pooling and DNS refresh | `UseSocketsHttpHandler` with `PooledConnectionLifetime` |
| Generated client from an interface | Refit: `dotnet add package Refit.HttpClientFactory`, `AddRefitClient<T>()` |
| Testing a client | `StubHandler` directly, or `ConfigurePrimaryHttpMessageHandler` in a `WebApplicationFactory` |
