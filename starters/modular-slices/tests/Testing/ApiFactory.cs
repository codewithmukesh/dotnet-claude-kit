using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ModularSlices.Modularity.Persistence;

namespace ModularSlices.Testing;

/// <summary>The real Api host against the test container, with test sign-in and a fixed clock.</summary>
public sealed class ApiFactory(string connectionString, IReadOnlyDictionary<string, string?>? settings = null)
    : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

    public string[] ModuleSchemas =>
        [.. Services.GetServices<ModuleContext>().Select(m => ModuleDbContext.SchemaFor(m.ContextType))];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:app", connectionString);
        builder.UseSetting("Logging:LogLevel:Default", "Warning");   // keep test output readable
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
            builder.UseSetting(key, value);

        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(TestAuth.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuth>(TestAuth.SchemeName, _ => { });
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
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

    /// <summary>A client signed in as <paramref name="userId"/> with exactly these permissions.</summary>
    public HttpClient ClientFor(string userId, params string[] permissions)
    {
        var client = AnonymousClient();
        client.DefaultRequestHeaders.Add(TestAuth.UserHeader, userId);
        client.DefaultRequestHeaders.Add(TestAuth.PermissionsHeader, string.Join(',', permissions));
        return client;
    }

    /// <summary>A client with no sign-in. HTTPS, because the Api redirects plain HTTP outside Development.</summary>
    public HttpClient AnonymousClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
