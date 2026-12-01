using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace ModularSlices.Api.Security;

/// <summary>
/// Production defaults for a JSON API: trusted proxies only, HSTS and HTTPS outside Development,
/// explicit CORS origins and security headers. Request body limits live in appsettings.json (Kestrel:Limits).
/// </summary>
internal static class ApiHardeningExtensions
{
    public const string CorsPolicy = "frontend";

    public static WebApplicationBuilder AddApiHardening(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration;

        // Behind a proxy or load balancer, only these may set X-Forwarded-For / X-Forwarded-Proto.
        // Without them every client shares the proxy's IP (breaking per-IP rate limits), or anyone can spoof theirs.
        builder.Services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var proxy in config.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            // KnownIPNetworks (System.Net.IPNetwork) replaces KnownNetworks, which is obsolete in .NET 10 (ASPDEPR005).
            foreach (var network in config.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        });

        builder.Services.AddHsts(options =>
        {
            options.MaxAge = TimeSpan.FromDays(365);
            options.IncludeSubDomains = true;
        });

        // Explicit origins from config; never AllowAnyOrigin, and never SetIsOriginAllowed(_ => true) with credentials.
        var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        builder.Services.AddCors(options => options.AddPolicy(CorsPolicy, policy => policy
            .WithOrigins(origins)
            .WithMethods("GET", "POST", "PUT", "DELETE")
            .WithHeaders("Authorization", "Content-Type")));

        return builder;
    }

    public static WebApplication UseApiHardening(this WebApplication app)
    {
        app.UseForwardedHeaders();   // first: everything after it sees the real scheme and client IP

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        app.Use(static (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            // The API serves JSON only; the Scalar UI (Development) needs scripts, so it is left out.
            if (!context.Request.Path.StartsWithSegments("/scalar", StringComparison.OrdinalIgnoreCase))
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            return next(context);
        });

        app.UseCors(CorsPolicy);
        return app;
    }
}
