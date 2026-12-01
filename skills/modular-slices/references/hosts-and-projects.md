# Modular Slices: Hosts and Project Files

The Api, Worker, Migrator and AppHost programs, and the project files and build rules every module shares. The building blocks they call are in `building-blocks.md`; the Worker's `AddOutboxWorker()` is in `outbox.md`. Hosts import `MyApp.Modularity` and `MyApp.Modularity.Events` (for `AddOutboxWorker`).

## Hosts

```csharp
// src/Api/Program.cs
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddModule<CatalogModule>();
builder.AddModule<OrdersModule>();
builder.AddModule<BillingModule>();

builder.Services.AddProblemDetails(/* options from "Problems and error codes" in building-blocks.md */);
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
// src/AppHost/AppHost.cs — Aspire 17: Microsoft.NET.Sdk project, Aspire.Hosting.AppHost + .Dotnet + .PostgreSQL
var builder = DistributedApplication.CreateBuilder(args);
var db = builder.AddPostgres("postgres").WithDataVolume().AddDatabase("app");

var migrator = builder.AddDotnetProject("migrator", "../Migrator/Migrator.csproj").WithReference(db).WaitFor(db);
builder.AddDotnetProject("api", "../Api/Api.csproj").WithReference(db).WaitForCompletion(migrator);
builder.AddDotnetProject("worker", "../Worker/Worker.csproj").WithReference(db).WaitForCompletion(migrator);

await builder.Build().RunAsync();
```

`Aspire.AppHost.Sdk` and `AddProject<T>` are deprecated in Aspire 17 (ASPIRE012), so the AppHost has no project references. Start it with `aspire run`; a C# AppHost needs the Aspire CLI (ASPIRE013). The runnable version is `starters/modular-slices/src/AppHost`.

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
<!-- src/Modules/Directory.Build.props: names assemblies MyApp.Modules.Orders and MyApp.Modules.Orders.Contracts -->
<Project>
  <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
  <PropertyGroup>
    <AssemblyName>MyApp.Modules.$(MSBuildProjectName)</AssemblyName>
    <RootNamespace>$(AssemblyName)</RootNamespace>
  </PropertyGroup>
</Project>
```

The architecture tests find module assemblies by the `MyApp.Modules.` prefix, so keep that naming. `ImplicitUsings` does not cover ASP.NET Core, EF Core or the building blocks, so add `<Using Include="..." />` items (or a `GlobalUsings.cs`) to module and host projects for the namespaces the samples assume: `Microsoft.AspNetCore.Http.HttpResults`, `Microsoft.AspNetCore.Routing`, `Microsoft.EntityFrameworkCore`, `FluentValidation`, `MyApp.Modularity` and its `.Errors`, `.Persistence` and `.Events` sub-namespaces. Contracts projects take none.

Package versions live in `Directory.Packages.props` (`ManagePackageVersionsCentrally`), which is why the `PackageReference` items above carry no version. Pin `Microsoft.EntityFrameworkCore*` and the Npgsql provider to the 10.x line while you target `net10.0`: `dotnet add package` without a version takes the newest stable release, which can be a major version your target framework cannot install.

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
  <!-- Test names follow MethodName_Scenario_ExpectedResult, which CA1707 rejects. -->
  <PropertyGroup Condition="$(MSBuildProjectName.EndsWith('.Tests'))">
    <NoWarn>$(NoWarn);CA1707</NoWarn>
  </PropertyGroup>
  <PropertyGroup Condition="'$(CI)' == 'true'">
    <RestoreLockedMode>true</RestoreLockedMode>
    <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>
  </PropertyGroup>
</Project>
```

`GenerateDocumentationFile` is on so unused usings (IDE0005) fail the build, and so request/response XML comments reach the OpenAPI document.
