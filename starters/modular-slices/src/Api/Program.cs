using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using ModularSlices.Api.Security;
using ModularSlices.Modularity;
using ModularSlices.Modularity.Errors;
using ModularSlices.Modules.Catalog;
using ModularSlices.Modules.Orders;
using ModularSlices.ServiceDefaults;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddModule<CatalogModule>();
builder.AddModule<OrdersModule>();

// Every error is ProblemDetails with a stable "code" and the trace ID, including the ones the framework writes.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    var problem = context.ProblemDetails;
    problem.Extensions.TryAdd("code", ErrorCodes.ForStatus(problem.Status ?? 500));
    problem.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
});
builder.Services.AddExceptionHandler<UnexpectedErrorHandler>();

// JWT bearer, configured from Authentication:Schemes:Bearer (Authority, ValidAudiences). "dotnet user-jwts" works locally.
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.AddApiHardening();
builder.AddApiRateLimiting();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseApiHardening();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseRateLimiter();      // after authentication, so signed-in users get their own partition
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.MapModules();
app.MapDefaultEndpoints();
await app.RunAsync();

/// <summary>Entry point; public and partial so tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
