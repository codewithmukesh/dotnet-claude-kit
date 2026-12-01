# Modular Slices: Testing

Every feature is tested through HTTP against a real PostgreSQL database. Tests use xUnit v3, Testcontainers and `WebApplicationFactory`. No mocking framework, no in-memory database: the bugs worth catching live in the parts those replace (SQL translation, constraints, transactions, filters, serialization, authorization).

## Layout

```
tests/
  Testing/                    # shared: ApiFixture, ApiFactory, TestAuth, helpers
  Architecture.Tests/         # see architecture-tests.md
  Orders.Tests/
    OrdersApi.cs              # route constants and "do the common thing" helpers for this module
    Features/
      PlaceOrder/PlaceOrderTests.cs
      CancelOrder/CancelOrderTests.cs
```

Test folders mirror `Features/`, so finding the tests for a slice is the same path in a different root.

## The fixture: one container per test assembly

```csharp
// tests/Testing/ApiFixture.cs
namespace MyApp.Testing;

public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private Respawner? respawner;

    public ApiFactory Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await postgres.StartAsync();
        Factory = new ApiFactory(postgres.GetConnectionString());
        await Factory.MigrateAsync();   // same code path as the Migrator host

        await using var connection = new NpgsqlConnection(postgres.GetConnectionString());
        await connection.OpenAsync();
        respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = Factory.ModuleSchemas,
            TablesToIgnore = [new Table("__ef_migrations")],
        });
    }

    /// <summary>Empties every module table. Call at the start of each test.</summary>
    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(postgres.GetConnectionString());
        await connection.OpenAsync();
        await respawner!.ResetAsync(connection);
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await postgres.DisposeAsync();
    }
}
```

```csharp
// tests/Orders.Tests/AssemblyInfo.cs: one fixture for the whole assembly
[assembly: AssemblyFixture(typeof(ApiFixture))]

// The test classes share that database, so they run one at a time: a reset in one class
// would otherwise wipe another class's data mid-test.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
```

One container per assembly keeps the suite fast; each test resets data, not the container. Classes inside an assembly run one at a time because they share the database. Test projects still run in parallel with each other, each with its own container. Without the attribute, resets race across classes: in the runnable starter, 18 of 28 Orders tests failed that way.

## The factory and test authentication

```csharp
public sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    public string[] ModuleSchemas =>
        [.. Services.GetServices<ModuleContext>().Select(m => ModuleDbContext.SchemaFor(m.ContextType))];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:app", connectionString);
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(TestAuth.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuth>(TestAuth.SchemeName, _ => { });
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.Zero)));
        });
    }

    public async Task MigrateAsync()
    {
        foreach (var module in Services.GetServices<ModuleContext>())
        {
            using var scope = Services.CreateScope();
            await ((DbContext)scope.ServiceProvider.GetRequiredService(module.ContextType)).Database.MigrateAsync();
        }
    }

    /// <summary>A client signed in with exactly these permissions, in this tenant.</summary>
    public HttpClient ClientWith(Guid tenantId, params string[] permissions)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(TestAuth.TenantHeader, tenantId.ToString());
        client.DefaultRequestHeaders.Add(TestAuth.PermissionsHeader, string.Join(',', permissions));
        return client;
    }
}
```

```csharp
/// <summary>Signs the request in with the tenant and permissions from test headers. Test hosts only.</summary>
internal sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string TenantHeader = "X-Test-Tenant";
    public const string PermissionsHeader = "X-Test-Permissions";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(TenantHeader, out var tenant))
            return Task.FromResult(AuthenticateResult.NoResult());

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, "test-user"),
            new("tenant", tenant.ToString()),
            .. Request.Headers[PermissionsHeader].ToString()
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => new Claim(PermissionExtensions.ClaimType, p)),
        ];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}
```

`FakeTimeProvider` comes from `Microsoft.Extensions.TimeProvider.Testing`. Because handlers take `TimeProvider`, time-dependent rules are testable without waiting.

## The four tests every feature gets

| Test | Proves |
|---|---|
| Success | The happy path returns the right status and body, and the change is visible through the API |
| Permission refusal | A user without the endpoint's permission gets 403 |
| Validation refusal | An invalid request gets 400 with `code: validation-failed` and the field named |
| Cross-tenant (multi-tenant apps) | Another tenant's record is a 404, never a 403 and never the data |

Add a test per business rule (each `Problems.Conflict` / `Problems.RuleBroken` code) on top.

```csharp
namespace MyApp.Orders.Tests.Features.PlaceOrder;

public sealed class PlaceOrderTests(ApiFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly Guid Tenant = Guid.CreateVersion7();

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task PlaceOrder_ProductExists_ReturnsCreatedOrder()
    {
        using var client = fixture.Factory.ClientWith(Tenant, OrdersPermissions.Manage, CatalogApi.Manage);
        var product = await CatalogApi.AddProductAsync(client, "Desk lamp", 40m);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(product.Id, 2), Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<OrderResponse>(Ct);
        Assert.Equal(80m, order!.Total);
    }

    [Fact]
    public async Task PlaceOrder_WithoutManagePermission_ReturnsForbidden()
    {
        using var client = fixture.Factory.ClientWith(Tenant, OrdersPermissions.View);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(Guid.CreateVersion7(), 1), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PlaceOrder_ZeroQuantity_ReturnsValidationProblem()
    {
        using var client = fixture.Factory.ClientWith(Tenant, OrdersPermissions.Manage);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(Guid.CreateVersion7(), 0), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Ct);
        Assert.Equal("validation-failed", problem!.Extensions["code"]?.ToString());
        Assert.Contains("quantity", problem.Errors.Keys);
    }

    [Fact]
    public async Task GetOrder_FromAnotherTenant_ReturnsNotFound()
    {
        using var owner = fixture.Factory.ClientWith(Tenant, OrdersPermissions.Manage, CatalogApi.Manage);
        using var stranger = fixture.Factory.ClientWith(Guid.CreateVersion7(), OrdersPermissions.View);
        var order = await OrdersApi.PlaceAsync(owner);

        using var response = await stranger.GetAsync($"{OrdersApi.Orders}/{order.Id}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PlaceOrder_UnknownProduct_ReturnsRuleBroken()
    {
        using var client = fixture.Factory.ClientWith(Tenant, OrdersPermissions.Manage);

        using var response = await client.PostAsJsonAsync(OrdersApi.Orders, new PlaceOrderRequest(Guid.CreateVersion7(), 1), Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("orders.product-not-found", await OrdersApi.CodeAsync(response));
    }
}
```

## Module API helpers

Each test project has one static class with the module's routes and helpers that perform common setup through the API, so tests read as behaviour and setup never reaches into another module's tables. A module's permission constants are `internal`, so another module's tests write the permission string in their helper (`CatalogApi.Manage = "catalog.manage"`) instead of referencing it:

```csharp
internal static class OrdersApi
{
    public const string Orders = "/api/v1/orders";

    public static async Task<OrderResponse> PlaceAsync(HttpClient client)
    {
        var product = await CatalogApi.AddProductAsync(client, "Notebook", 5m);
        using var response = await client.PostAsJsonAsync(Orders, new PlaceOrderRequest(product.Id, 1));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
    }

    public static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return json.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }
}
```

## Events and the worker

Tests never start the `OutboxWorker`. After the action, call `IOutboxDispatcher.DispatchPendingAsync` from the factory's services and assert the consumer's effect through the consuming module's API. See `outbox.md`.

## Running the tests

On the .NET 10 SDK, `dotnet test` runs xUnit v3 projects through Microsoft.Testing.Platform, and the SDK requires an opt-in in `global.json`. Without it the build stops with "Testing with VSTest target is no longer supported". Test projects need only the `xunit.v3` package (no `Microsoft.NET.Test.Sdk`):

```json
{ "test": { "runner": "Microsoft.Testing.Platform" } }
```

## What not to do

- **No `UseInMemoryDatabase` or SQLite stand-ins.** They skip query filters behaving like PostgreSQL, `jsonb`, `xmin` concurrency and `FOR UPDATE SKIP LOCKED`.
- **No mocks of your own modules.** If Orders calls `ICatalog`, the test runs the real Catalog module and sets up the product through the Catalog API.
- **No asserting on handler internals.** Assert status codes, response bodies and what a follow-up GET returns.
- **No shared state between tests.** Reset at the start of each test; never rely on test order.
