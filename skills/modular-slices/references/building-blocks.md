# Modular Slices: Building Blocks

The shared `Modularity` project every module and host references. It is the only shared code with behaviour; module contracts stay plain. Copy these files and rename the `MyApp` prefix. Everything here targets `net10.0` with EF Core 10 and Npgsql.

## Solution layout

```
MyApp.slnx
Directory.Build.props              # strict build rules, see the end of this file
Directory.Packages.props           # central package versions
src/
  Modularity/                      # IModule, IEndpoint, IHandler, discovery, ModuleDbContext, Problems, outbox
  Modules/
    Catalog/
      Catalog/                     # implementation (references Modularity + Catalog.Contracts)
      Catalog.Contracts/           # no references at all, except other contracts
    Orders/
      Orders/                      # references Modularity, Orders.Contracts, Catalog.Contracts
      Orders.Contracts/
  Api/                             # HTTP host: AddModule<...>() per module, MapModules()
  Worker/                          # outbox delivery and scheduled jobs: AddModule<...>() per module
  Migrator/                        # applies every module's migrations, then exits
  AppHost/                         # Aspire: Postgres + the three hosts
  ServiceDefaults/
tests/
  Architecture.Tests/
  Testing/                         # ApiFixture, test auth, shared helpers
  Orders.Tests/
```

## IModule

```csharp
namespace MyApp.Modularity;

/// <summary>A business module. Hosts add it with one line: builder.AddModule&lt;OrdersModule&gt;().</summary>
public interface IModule
{
    /// <summary>Display name and OpenAPI tag, for example "Orders".</summary>
    string Name { get; }

    /// <summary>URL segment under /api/v1, lower-case kebab case. Never changes once clients use it.</summary>
    string RouteSegment { get; }

    /// <summary>Registers the module's DbContext, contract implementations and event consumers. Runs in every host.</summary>
    void AddServices(IServiceCollection services, IConfiguration configuration);

    /// <summary>Optional: endpoints that are not features. Feature endpoints are discovered.</summary>
    void MapEndpoints(IEndpointRouteBuilder endpoints) { }
}
```

## IEndpoint and IHandler

```csharp
namespace MyApp.Modularity;

/// <summary>One feature's HTTP endpoint. Discovered in the module's assembly; no registration needed.</summary>
public interface IEndpoint
{
    /// <summary>Maps the route. <paramref name="endpoints"/> is already the module group /api/v1/{segment}.</summary>
    void Map(IEndpointRouteBuilder endpoints);
}

/// <summary>
/// Marks a feature handler so the module registers it as scoped. Handlers have different
/// HandleAsync signatures, so the interface has no members.
/// </summary>
#pragma warning disable CA1040 // Intentional marker interface.
public interface IHandler;
#pragma warning restore CA1040
```

## Discovery and registration

```csharp
namespace MyApp.Modularity;

internal static class FeatureDiscovery
{
    public static IEnumerable<Type> Handlers(Assembly assembly) => Concrete<IHandler>(assembly);

    public static IEnumerable<IEndpoint> Endpoints(Assembly assembly) =>
        Concrete<IEndpoint>(assembly).Select(t => (IEndpoint)Activator.CreateInstance(t)!);

    // Sorted so routes and the OpenAPI document come out in the same order on every build.
    private static IEnumerable<Type> Concrete<T>(Assembly assembly) =>
        assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(T).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal);
}

public sealed class ModuleRegistry
{
    private readonly List<IModule> modules = [];

    public IReadOnlyList<IModule> Modules => modules;

    internal void Add(IModule module)
    {
        if (modules.Exists(m => m.GetType() == module.GetType()))
            throw new InvalidOperationException($"{module.GetType().Name} is added twice.");
        if (modules.Exists(m => m.RouteSegment == module.RouteSegment))
            throw new InvalidOperationException($"Route segment '{module.RouteSegment}' is used by two modules.");
        modules.Add(module);
    }
}

public static class ModuleExtensions
{
    public const string ApiPrefix = "/api/v1";

    public static IHostApplicationBuilder AddModule<TModule>(this IHostApplicationBuilder builder)
        where TModule : IModule, new()
    {
        var module = new TModule();
        var registry = Registry(builder.Services);
        registry.Add(module);

        var assembly = typeof(TModule).Assembly;
        builder.Services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        foreach (var handler in FeatureDiscovery.Handlers(assembly))
            builder.Services.AddScoped(handler);

        module.AddServices(builder.Services, builder.Configuration);
        return builder;
    }

    /// <summary>Maps every module under /api/v1/{segment}, tagged with its name, with request validation on.</summary>
    public static IEndpointRouteBuilder MapModules(this IEndpointRouteBuilder app)
    {
        var registry = app.ServiceProvider.GetRequiredService<ModuleRegistry>();
        var api = app.MapGroup(ApiPrefix)
            .AddEndpointFilterFactory(RequestValidation.Create)
            .ProducesValidationProblem();

        foreach (var module in registry.Modules)
        {
            var group = api.MapGroup("/" + module.RouteSegment).WithTags(module.Name);
            module.MapEndpoints(group);
            foreach (var endpoint in FeatureDiscovery.Endpoints(module.GetType().Assembly))
                endpoint.Map(group);
        }

        return app;
    }

    private static ModuleRegistry Registry(IServiceCollection services)
    {
        if (services.FirstOrDefault(d => d.ServiceType == typeof(ModuleRegistry))?.ImplementationInstance
            is ModuleRegistry existing)
            return existing;

        // Shared services, registered once when the first module is added.
        var registry = new ModuleRegistry();
        services.AddSingleton(registry);
        services.TryAddSingleton(TimeProvider.System);
        services.AddOutbox();
        return registry;
    }
}
```

## Request validation filter

One endpoint filter factory validates every parameter that has a FluentValidation validator. Endpoints without validated parameters get no filter at all, so there is no per-request cost for them.

```csharp
namespace MyApp.Modularity;

internal static class RequestValidation
{
    public static EndpointFilterDelegate Create(EndpointFilterFactoryContext context, EndpointFilterDelegate next)
    {
        var isService = context.ApplicationServices.GetRequiredService<IServiceProviderIsService>();
        var targets = context.MethodInfo.GetParameters()
            .Select(p => (p.Position, Validator: typeof(IValidator<>).MakeGenericType(p.ParameterType)))
            .Where(t => isService.IsService(t.Validator))
            .ToArray();

        if (targets.Length == 0)
            return next;

        return async invocation =>
        {
            var http = invocation.HttpContext;
            var errors = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            foreach (var (position, validatorType) in targets)
            {
                if (invocation.Arguments[position] is not { } model)
                    continue;

                var validator = (IValidator)http.RequestServices.GetRequiredService(validatorType);
                var result = await validator.ValidateAsync(new ValidationContext<object>(model), http.RequestAborted);
                foreach (var failure in result.Errors)
                {
                    var key = JsonName(failure.PropertyName);
                    if (!errors.TryGetValue(key, out var messages))
                        errors[key] = messages = [];
                    messages.Add(failure.ErrorMessage);
                }
            }

            return errors.Count == 0
                ? await next(invocation)
                : TypedResults.ValidationProblem(
                    errors.ToDictionary(e => e.Key, e => e.Value.ToArray()),
                    extensions: new Dictionary<string, object?> { ["code"] = ErrorCodes.ValidationFailed });
        };
    }

    // "Lines[0].ProductId" -> "lines[0].productId", matching the JSON the client sent.
    private static string JsonName(string path) =>
        string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
```

## Problems and error codes

Every error response is ProblemDetails with a `code` extension that clients can switch on. General codes come from the status; business codes are `<module>.<reason>`.

```csharp
namespace MyApp.Modularity.Errors;

public static class ErrorCodes
{
    public const string ValidationFailed = "validation-failed";
    public const string Unauthenticated = "unauthenticated";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not-found";
    public const string Conflict = "conflict";
    public const string StaleVersion = "stale-version";
    public const string RuleBroken = "rule-broken";
    public const string ServerError = "server-error";

    public static string ForStatus(int status) => status switch
    {
        400 => ValidationFailed,
        401 => Unauthenticated,
        403 => Forbidden,
        404 => NotFound,
        409 => Conflict,
        422 => RuleBroken,
        >= 500 => ServerError,
        _ => "bad-request",
    };
}

public static partial class Problems
{
    /// <summary>404. Also the answer for another tenant's record: never reveal that it exists.</summary>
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
```

Host wiring that adds the general code and the trace ID to every ProblemDetails, including the ones the framework writes (401, 403, 404 from routing, 500):

```csharp
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    var problem = context.ProblemDetails;
    problem.Extensions.TryAdd("code", ErrorCodes.ForStatus(problem.Status ?? 500));
    problem.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
});
builder.Services.AddExceptionHandler<UnexpectedErrorHandler>();
```

```csharp
/// <summary>The only place that catches everything. Maps a lost concurrency race to 409; the rest to 500.</summary>
internal sealed class UnexpectedErrorHandler(IProblemDetailsService problems, ILogger<UnexpectedErrorHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, code) = exception is DbUpdateConcurrencyException
            ? (StatusCodes.Status409Conflict, ErrorCodes.StaleVersion)
            : (StatusCodes.Status500InternalServerError, ErrorCodes.ServerError);

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception");

        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = { Status = status, Extensions = { ["code"] = code } },
        });
    }
}
```

## Permissions per endpoint

Each endpoint declares the permission it needs. A permission is a string such as `orders.manage`; the module declares its permissions in one static class and the token (or a claims transformation) carries the user's permissions as claims.

```csharp
public static class PermissionExtensions
{
    public const string ClaimType = "permission";

    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(policy => policy.RequireClaim(ClaimType, permission));
}

internal static class OrdersPermissions
{
    public const string View = "orders.view";
    public const string Manage = "orders.manage";
}
```

Set a fallback policy so an endpoint that forgets to declare anything still requires a signed-in user, and add an architecture test that every endpoint has either a permission or `AllowAnonymous`:

```csharp
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
```

## ModuleDbContext

One database, one schema per module. The schema comes from the context name (`OrdersDbContext` owns `orders`), so nobody picks it by hand. Every module context also carries its outbox and inbox tables (see `outbox.md`).

```csharp
namespace MyApp.Modularity.Persistence;

public interface IVersioned { uint Version { get; } }
public interface IArchivable { bool Archived { get; } }
public interface ITenantOwned { Guid TenantId { get; } }

public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options)
{
    public const string ArchiveFilter = "archive";
    public const string TenantFilter = "tenant";

    /// <summary>Set by AddModuleDbContext from the request or job scope. Null outside a tenant.</summary>
    internal ITenantContext? Tenant { get; set; }

    internal Guid CurrentTenantId => Tenant?.TenantId
        ?? throw new InvalidOperationException($"{GetType().Name} has no tenant; tenant data cannot be read here.");

    public string Schema => SchemaFor(GetType());

    public static string SchemaFor(Type contextType) =>
        contextType.Name.EndsWith("DbContext", StringComparison.Ordinal)
            ? ToSnakeCase(contextType.Name[..^"DbContext".Length])
            : throw new InvalidOperationException($"{contextType.Name} must be named <Module>DbContext.");

    /// <summary>Configure the module's entities here. The base sets the schema and shared rules.</summary>
    protected abstract void ConfigureModel(ModelBuilder modelBuilder);

    protected sealed override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        ConfigureModel(modelBuilder);
        OutboxTables.Configure(modelBuilder);

        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(e => !e.IsOwned()))
        {
            var type = entity.ClrType;
            if (typeof(IVersioned).IsAssignableFrom(type))
                modelBuilder.Entity(type).Property(nameof(IVersioned.Version)).IsRowVersion(); // xmin on PostgreSQL

            if (typeof(IArchivable).IsAssignableFrom(type))
                modelBuilder.Entity(type).HasQueryFilter(ArchiveFilter, Filter(type, e =>
                    Expression.Not(Expression.Property(e, nameof(IArchivable.Archived)))));

            if (typeof(ITenantOwned).IsAssignableFrom(type))
                modelBuilder.Entity(type).HasQueryFilter(TenantFilter, Filter(type, e =>
                    Expression.Equal(
                        Expression.Property(e, nameof(ITenantOwned.TenantId)),
                        Expression.Property(Expression.Constant(this), nameof(CurrentTenantId)))));
        }
    }

    private static LambdaExpression Filter(Type type, Func<ParameterExpression, Expression> body)
    {
        var e = Expression.Parameter(type, "e");
        return Expression.Lambda(body(e), e);
    }

    private static string ToSnakeCase(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}
```

Named query filters (`HasQueryFilter(name, ...)`) are new in EF Core 10. They let a "show archived" query lift only the archive filter with `IgnoreQueryFilters([ModuleDbContext.ArchiveFilter])` while the tenant filter stays on. Add an architecture test that only the archive filter is ever lifted.

Registration, with each module's migration history in its own schema so modules migrate independently:

```csharp
/// <summary>One registered module DbContext type.</summary>
public sealed record ModuleContext(Type ContextType);

public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services)
    where TContext : ModuleDbContext
{
    var schema = ModuleDbContext.SchemaFor(typeof(TContext));
    services.AddSingleton(new ModuleContext(typeof(TContext)));   // read by the Migrator and the outbox dispatcher
    services.AddDbContext<TContext>((provider, options) =>
    {
        var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString("app");
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations", schema))
               .UseSnakeCaseNamingConvention();
    });
    return services;
}
```

`UseSnakeCaseNamingConvention()` comes from `EFCore.NamingConventions`. Tenant wiring (setting `Tenant` from a scoped `ITenantContext`) is left out above; set it in the `AddDbContext` factory or through an `IDbContextFactory`, never from a static.

## A module class

```csharp
namespace MyApp.Modules.Orders;

/// <summary>Orders: placing, paying and cancelling orders.</summary>
public sealed class OrdersModule : IModule
{
    public string Name => "Orders";

    public string RouteSegment => "orders";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<OrdersDbContext>();

        // What other modules may call (declared in Orders.Contracts).
        services.AddScoped<IOrders, OrdersService>();

        // Events from other modules this module reacts to.
        services.AddEventConsumer<PaymentReceived, MarkOrderPaid, OrdersDbContext>();
    }
}
```

## A full feature

```csharp
// Features/PlaceOrder/PlaceOrderRequest.cs
namespace MyApp.Modules.Orders.Features.PlaceOrder;

/// <summary>Places an order for one product.</summary>
public sealed record PlaceOrderRequest(Guid ProductId, int Quantity);
```

```csharp
// Features/PlaceOrder/PlaceOrderRequestValidator.cs
internal sealed class PlaceOrderRequestValidator : AbstractValidator<PlaceOrderRequest>
{
    public PlaceOrderRequestValidator()
    {
        RuleFor(r => r.ProductId).NotEmpty();
        RuleFor(r => r.Quantity).InclusiveBetween(1, 100);
    }
}
```

```csharp
// Features/PlaceOrder/PlaceOrderEndpoint.cs
internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/", HandleAsync)
            .RequirePermission(OrdersPermissions.Manage)
            .WithName("PlaceOrder")
            .WithSummary("Places an order");

    private static Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, PlaceOrderHandler handler, CancellationToken ct) =>
        handler.HandleAsync(request, ct);
}
```

```csharp
// Features/PlaceOrder/PlaceOrderHandler.cs
internal sealed class PlaceOrderHandler(OrdersDbContext db, ICatalog catalog, TimeProvider clock) : IHandler
{
    public async Task<Results<Created<OrderResponse>, ProblemHttpResult>> HandleAsync(
        PlaceOrderRequest request, CancellationToken ct)
    {
        if (await catalog.FindProductAsync(request.ProductId, ct) is not { } product)
            return Problems.RuleBroken("orders.product-not-found", "The product does not exist or is no longer sold.");

        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            ProductId = product.Id,
            Quantity = request.Quantity,
            Total = product.Price * request.Quantity,
            PlacedAt = clock.GetUtcNow(),
        };
        db.Orders.Add(order);
        db.Publish(new OrderPlaced(order.Id, order.Total), clock);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"{ModuleExtensions.ApiPrefix}/orders/{order.Id}", OrderResponse.From(order));
    }
}
```

```csharp
// Features/Common/OrderResponse.cs: shared by several features of this module
public sealed record OrderResponse(Guid Id, Guid ProductId, int Quantity, decimal Total, DateTimeOffset PlacedAt)
{
    internal static OrderResponse From(Order order) =>
        new(order.Id, order.ProductId, order.Quantity, order.Total, order.PlacedAt);
}
```

A read feature returns `Results<Ok<OrderResponse>, ProblemHttpResult>` and uses `AsNoTracking()` with a projection. Feature-specific responses live in the feature folder; a response several features return lives in `Features/Common/`.

## Hosts

```csharp
// src/Api/Program.cs
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddModule<CatalogModule>();
builder.AddModule<OrdersModule>();
builder.AddModule<BillingModule>();

builder.Services.AddProblemDetails(/* as above */);
builder.Services.AddExceptionHandler<UnexpectedErrorHandler>();
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddOpenApi();

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.MapOpenApi();
app.MapModules();
app.MapDefaultEndpoints();
app.Run();

public partial class Program;   // for WebApplicationFactory<Program>
```

```csharp
// src/Worker/Program.cs: same modules, no HTTP; delivers events and runs scheduled jobs
var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults();
builder.AddModule<CatalogModule>();
builder.AddModule<OrdersModule>();
builder.AddModule<BillingModule>();
builder.Services.AddOutboxWorker();
builder.Build().Run();
```

```csharp
// src/Migrator/Program.cs: applies every module's migrations, then exits
var builder = Host.CreateApplicationBuilder(args);
builder.AddModule<CatalogModule>();
builder.AddModule<OrdersModule>();
builder.AddModule<BillingModule>();
using var host = builder.Build();
foreach (var module in host.Services.GetServices<ModuleContext>())
{
    using var scope = host.Services.CreateScope();
    var db = (DbContext)scope.ServiceProvider.GetRequiredService(module.ContextType);
    await db.Database.MigrateAsync();
}
```

```csharp
// src/AppHost/AppHost.cs
var builder = DistributedApplication.CreateBuilder(args);
var db = builder.AddPostgres("postgres").WithDataVolume().AddDatabase("app");

var migrator = builder.AddProject<Projects.Migrator>("migrator").WithReference(db).WaitFor(db);
builder.AddProject<Projects.Api>("api").WithReference(db).WaitForCompletion(migrator);
builder.AddProject<Projects.Worker>("worker").WithReference(db).WaitForCompletion(migrator);

builder.Build().Run();
```

Why three hosts: the API scales with traffic, the worker must not run once per API replica, and migrations must finish before either starts. Running migrations at API start-up races when there are several replicas.

## Project files

```xml
<!-- Orders.Contracts.csproj: no references at all -->
<Project Sdk="Microsoft.NET.Sdk" />
```

```xml
<!-- Orders.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <InternalsVisibleTo Include="MyApp.Orders.Tests" />
  </ItemGroup>
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Design" PrivateAssets="all" />
    <ProjectReference Include="..\..\..\Modularity\Modularity.csproj" />
    <ProjectReference Include="..\Orders.Contracts\Orders.Contracts.csproj" />
    <ProjectReference Include="..\..\Catalog\Catalog.Contracts\Catalog.Contracts.csproj" />
  </ItemGroup>
</Project>
```

```xml
<!-- Directory.Build.props -->
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>

    <!-- Strict from day one: relaxing rules later is easy, tightening them is not. -->
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest</AnalysisLevel>
    <AnalysisMode>Recommended</AnalysisMode>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <NoWarn>$(NoWarn);CS1591</NoWarn>

    <!-- Lock files pin every package; CI restores in locked mode. -->
    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
  </PropertyGroup>
  <PropertyGroup Condition="'$(CI)' == 'true'">
    <RestoreLockedMode>true</RestoreLockedMode>
    <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>
  </PropertyGroup>
</Project>
```

`GenerateDocumentationFile` is on so unused usings (IDE0005) fail the build, and so request/response XML comments reach the OpenAPI document.
