# Project Structure and Tech-Stack Defaults

Solution layout, build configuration and the kit's stack defaults for a new .NET 10 solution. Pick the architecture first (`SKILL.md`); this file covers what goes around it. Module-level layout (two projects per module, hosts, `Modules/Directory.Build.props`) is in `skills/modular-slices/references/hosts-and-projects.md`.

## Principles

1. **Central package management.** `Directory.Packages.props` holds every version. No `Version=` in a `.csproj`. One place to upgrade, no drift.
2. **Shared build properties once.** `Directory.Build.props` holds target framework, nullable, analyzers and warnings policy. Projects repeat nothing.
3. **`.slnx` for solutions.** The XML solution format is readable and merge-friendly. The .NET 10 SDK creates it by default.
4. **`src/` and `tests/` are separate trees.** Nothing under `src/` references a test project.
5. **Strict from day one.** Warnings as errors and analyzers on at the start; loosening a rule later is easy, tightening it is not.
6. **Never type package versions from memory.** Run `dotnet add package <name>` and let NuGet pick the current stable release, except `Microsoft.*` and EF Core on net10.0: look up the newest 10.0.x (`dotnet package search <id> --exact-match`) and pass it with `--version`, since an unversioned add now resolves 11.x.

## Patterns

### Solution layout by architecture

```
MyApp/
  MyApp.slnx
  Directory.Build.props
  Directory.Packages.props
  .editorconfig
  .gitignore
  global.json
  src/
  tests/
```

| Architecture | `src/` contents |
|--------------|-----------------|
| Modular slices | `Modularity/`, `Modules/<Name>/<Name>` + `<Name>.Contracts`, `Api/`, `Worker/`, `Migrator/`, `AppHost/`, `ServiceDefaults/` |
| Single-project VSA | `MyApp.Api/` only (Features, Persistence, Infrastructure folders) |
| Clean Architecture / DDD | `MyApp.Domain/`, `MyApp.Application/`, `MyApp.Infrastructure/`, `MyApp.Api/` |

Tests: `tests/MyApp.Api.Tests/` (integration, through HTTP), plus `MyApp.Architecture.Tests/` when the architecture has rules worth enforcing (always for modules and Clean Architecture).

### Directory.Build.props

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>

    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <AnalysisLevel>latest</AnalysisLevel>
    <AnalysisMode>Recommended</AnalysisMode>
    <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <NoWarn>$(NoWarn);CS1591</NoWarn>
  </PropertyGroup>

  <!-- Test names follow MethodName_Scenario_ExpectedResult, which CA1707 rejects. -->
  <PropertyGroup Condition="$(MSBuildProjectName.EndsWith('.Tests'))">
    <NoWarn>$(NoWarn);CA1707</NoWarn>
  </PropertyGroup>
</Project>
```

`GenerateDocumentationFile` is on so unused usings (IDE0005) fail the build, and so XML comments on request and response records reach the OpenAPI document. Add `RestorePackagesWithLockFile` plus `RestoreLockedMode` in CI if you want fully reproducible restores.

### Directory.Packages.props

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>

  <ItemGroup>
    <!-- x.y.z is a placeholder. `dotnet add package <name>` writes the current
         stable version here. Microsoft.* and EF Core must stay on 10.0.x while
         you target net10.0, so pin the newest 10.0.x for those. -->
    <PackageVersion Include="FluentValidation.DependencyInjectionExtensions" Version="x.y.z" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore" Version="x.y.z" />
    <PackageVersion Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="x.y.z" />
    <PackageVersion Include="Serilog.AspNetCore" Version="x.y.z" />
    <PackageVersion Include="OpenTelemetry.Extensions.Hosting" Version="x.y.z" />
    <PackageVersion Include="xunit.v3" Version="x.y.z" />
    <PackageVersion Include="Microsoft.AspNetCore.Mvc.Testing" Version="x.y.z" />
    <PackageVersion Include="Testcontainers.PostgreSql" Version="x.y.z" />
  </ItemGroup>
</Project>
```

With central management on, `dotnet add package` writes the version into this file and a bare `<PackageReference>` into the project.

### Project file

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <!-- TargetFramework comes from Directory.Build.props; versions come from Directory.Packages.props -->
  <ItemGroup>
    <PackageReference Include="FluentValidation.DependencyInjectionExtensions" />
    <PackageReference Include="Microsoft.EntityFrameworkCore" />
    <PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" />
    <PackageReference Include="Serilog.AspNetCore" />
  </ItemGroup>
</Project>
```

### global.json

Pins the SDK and opts `dotnet test` into Microsoft.Testing.Platform mode. Keep the `test` block for xUnit v3: on the .NET 10 SDK, `dotnet test` refuses to run Testing Platform test projects without it:

```json
{
  "sdk": { "version": "10.0.100", "rollForward": "latestFeature" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

Use the SDK version you actually have installed (`dotnet --version`) as the floor.

### .slnx

```xml
<Solution>
  <Folder Name="/src/">
    <Project Path="src/MyApp.Api/MyApp.Api.csproj" />
    <Project Path="src/MyApp.Domain/MyApp.Domain.csproj" />
    <Project Path="src/MyApp.Application/MyApp.Application.csproj" />
    <Project Path="src/MyApp.Infrastructure/MyApp.Infrastructure.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/MyApp.Api.Tests/MyApp.Api.Tests.csproj" />
  </Folder>
</Solution>
```

Create it with `dotnet new sln` (slnx is the default format on the .NET 10 SDK) and add projects with `dotnet sln add`. Convert an old `.sln` with `dotnet sln MyApp.sln migrate`.

### .editorconfig and analyzers

Keep style rules in `.editorconfig` and let `EnforceCodeStyleInBuild` turn them into build errors. A minimal core that matches the kit's coding style:

```ini
root = true

[*.cs]
indent_style = space
indent_size = 4
end_of_line = lf
insert_final_newline = true

csharp_style_namespace_declarations = file_scoped:error
csharp_style_prefer_primary_constructors = true:warning
csharp_style_expression_bodied_methods = when_on_single_line:suggestion
dotnet_style_collection_initializer = true:warning
csharp_style_var_for_built_in_types = false:suggestion
dotnet_diagnostic.IDE0005.severity = error      # unused usings
dotnet_diagnostic.IDE0161.severity = error      # file-scoped namespaces

# Tests: names like Method_Scenario_Result
[tests/**.cs]
dotnet_diagnostic.CA1707.severity = none
```

Built-in .NET analyzers are on through `AnalysisLevel` and `AnalysisMode`. Add `Roslynator.Analyzers` or `Meziantou.Analyzer` as `PrivateAssets="all"` package references only if the team wants more; do not stack three analyzer packages by default.

### Naming conventions

| Element | Convention | Example |
|---------|-----------|---------|
| Solution | `AppName` or `Company.AppName` | `MyApp.slnx` |
| Project | `AppName.Layer`, or `AppName.Modules.<Module>` in modular slices | `MyApp.Api`, `MyApp.Modules.Orders` |
| Namespace | Matches folder path | `MyApp.Api.Features.Orders` |
| Feature folder | Verb phrase, PascalCase | `Features/PlaceOrder/` |
| Test project | `ProjectName.Tests` | `MyApp.Api.Tests` |

### Test project baseline

```csharp
using Testcontainers.PostgreSql;
using Xunit;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17").Build();

    public string ConnectionString => container.GetConnectionString();

    public ValueTask InitializeAsync() => new(container.StartAsync());

    public ValueTask DisposeAsync() => container.DisposeAsync();
}
```

xUnit v3 uses `ValueTask` for `IAsyncLifetime`. Share the fixture with `ICollectionFixture<DatabaseFixture>`. Full setup is in `skills/modular-slices/references/testing.md` and the `testing` skill.

## Tech-stack defaults

Recommend a default, give the trade-off in one line, and let the user override. Built-in .NET beats a third-party package where it is good enough.

| Dimension | Default | Why | Alternatives |
|-----------|---------|-----|--------------|
| Database | PostgreSQL | Open source, strong EF Core provider, first-class Testcontainers | SQL Server when the organization runs it; SQLite for tools |
| Auth | JWT Bearer | Simplest secure default for APIs | OIDC (Keycloak, Auth0, Entra) once an external IdP exists |
| Caching | `HybridCache` | Built in, stampede protection, L1 + L2 | Add Redis only as its L2 backend |
| Messaging | Built-in per-module outbox/inbox | Transactional events with no broker | Azure Service Bus or RabbitMQ client when events leave the process |
| Observability | Serilog + OpenTelemetry | Structured logs and traces from day one are cheap; retrofitting is not | Plain `ILogger` for throwaway tools |
| Resilience | `AddStandardResilienceHandler()` (Polly v8) | One line for production-grade HTTP defaults | Hand-built pipelines for special cases |
| API docs | Built-in OpenAPI + Scalar | Framework-maintained; no Swashbuckle | None |
| Testing | xUnit v3 + Testcontainers | Real database in tests | None: no in-memory providers |

License note: MediatR v13+, MassTransit v9+ and FluentAssertions v8+ went commercial. The kit avoids them: plain handlers (or the MIT source-generated Mediator library where pipeline behaviors are wanted), the built-in outbox, and plain xUnit asserts.

Each choice maps to a skill to load when working in that area: `ef-core`, `authentication`, `caching`, `messaging`, `serilog`, `opentelemetry`, `resilience`, `openapi`, `scalar`, `testing`.

## Anti-patterns

### Scattered package versions

```xml
<!-- BAD: versions in each .csproj drift apart -->
<PackageReference Include="Serilog.AspNetCore" Version="a.b.c" />   <!-- Project A -->
<PackageReference Include="Serilog.AspNetCore" Version="d.e.f" />   <!-- Project B -->

<!-- GOOD: Directory.Packages.props holds the version, the .csproj does not -->
<PackageReference Include="Serilog.AspNetCore" />
```

### Repeated build properties

```xml
<!-- BAD: the same block in every .csproj -->
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <Nullable>enable</Nullable>
  <ImplicitUsings>enable</ImplicitUsings>
</PropertyGroup>

<!-- GOOD: once in Directory.Build.props, inherited everywhere -->
```

### Test projects under src/

```
# BAD
src/MyApp.Api/
src/MyApp.Api.Tests/

# GOOD
src/MyApp.Api/
tests/MyApp.Api.Tests/
```

### Versions typed from memory

```bash
# BAD: training-data version, likely outdated
dotnet add package Serilog.AspNetCore --version 8.0.0

# GOOD: NuGet resolves the current stable release
dotnet add package Serilog.AspNetCore
```

### Prescribing the stack without asking

```
# BAD
"You should use PostgreSQL and RabbitMQ."   # team runs SQL Server, has no cross-service events

# GOOD: default, trade-off, question
"Kit default is PostgreSQL. Is there a constraint, like existing SQL Server licenses, that should override it?"
```

### Re-running workflows owned elsewhere

Initialization and CLAUDE.md generation belong to `dotnet-init`, codebase grading to `/verify health`, upgrades and schema changes to `migrate`. Route there instead of improvising.

## Decisions

| Scenario | Recommendation |
|----------|---------------|
| New solution | `.slnx`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig` |
| Package versions | Central; `dotnet add package`, with `--version <newest 10.0.x>` for Microsoft.* and EF Core on net10.0 |
| Shared build settings | `Directory.Build.props`, warnings as errors |
| SDK pinning | `global.json` with `rollForward: latestFeature` |
| Common usings | `<Using Include="..." />` items in `Directory.Build.props` or a `GlobalUsings.cs` per project |
| Small API, 1 to 2 devs | One project (`MyApp.Api`), single-project VSA |
| Several business areas | Modular slices; layout in `modular-slices` |
| Layered team standard | Domain, Application, Infrastructure, Api |
| Tech stack question | The defaults table above |
| "Set this project up for Claude Code" | `dotnet-init` |
| "How healthy is this codebase?" | `/verify health` |
| Upgrade .NET or packages | `migrate` |
