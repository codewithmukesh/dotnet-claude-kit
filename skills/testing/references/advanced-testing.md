# Advanced Testing: Property-Based, Aspire, Benchmarks

Load on demand from the `testing` skill. All samples target .NET 10, C# 14, xUnit v3 and plain `Assert` (no FluentAssertions; v8+ is commercial).

Install packages without `--version` so you get the latest stable. Microsoft.* and Aspire packages must match the solution's major (Aspire 17 across the board).

## 1. Property-Based Testing

A property test states a rule that must hold for ALL inputs. The library generates hundreds of inputs, and on failure shrinks to the smallest counterexample and prints a seed to replay it.

**Use it for:** parsers, serializers (round-trips), money and date math, allocation/splitting, domain invariants, anything with an inverse operation.
**Skip it for:** CRUD endpoints, EF queries, UI, anything needing a real database or network per case (100+ iterations is slow, and the "rule" is usually an example in disguise). Use example tests there.

### Library choice: CsCheck default, FsCheck as option

| | CsCheck (default) | FsCheck.Xunit.v3 |
|---|---|---|
| Style | Plain C# generators, `.Sample(...)` inside any `[Fact]` | `[Property]` attribute, F#-flavoured API |
| xUnit v3 coupling | None (framework-agnostic) | Dedicated package `FsCheck.Xunit.v3` |
| Shrinking | Automatic for composed generators, no shrinker code | Via `Arbitrary` shrinkers |
| Replay | Seed string, or env var `CsCheck_Seed` | `Replay = "seed,gamma"` on `[Property]` |

Why CsCheck: it is C#-native, needs no test-framework adapter (nothing to break on the next xUnit major), and composed generators shrink for free. Pick FsCheck when the team already knows it or wants `[Property]` ergonomics.

```bash
dotnet add package CsCheck
dotnet add package FsCheck.Xunit.v3   # optional; the name is FsCheck.Xunit.v3, not FsCheck.Xunit
```

### System under test

```csharp
namespace Orders;

public sealed record Money(long Cents, string Currency)
{
    public override string ToString() => $"{Currency} {Cents}";

    public static Money Parse(string text)
    {
        var parts = text.Split(' ', 2);
        return new Money(long.Parse(parts[1]), parts[0]);
    }

    // Splits into `parts` shares; remainder cents go to the first shares.
    public Money[] Allocate(int parts)
    {
        var share = Cents / parts;
        var remainder = (int)(Cents % parts);
        return [.. Enumerable.Range(0, parts)
            .Select(i => this with { Cents = share + (i < remainder ? 1 : 0) })];
    }
}
```

### Generators, round-trip and invariant (CsCheck)

```csharp
using CsCheck;

namespace Orders.Tests;

public sealed class MoneyPropertyTests
{
    // Build domain generators once; compose them in every property.
    private static readonly Gen<Money> AnyMoney =
        Gen.Select(Gen.Long[0, 1_000_000_000], Gen.OneOf("USD", "EUR", "INR"),
            (cents, currency) => new Money(cents, currency));

    [Fact]
    public void ParseToString_AnyMoney_RoundTrips() =>
        AnyMoney.Sample(m => Assert.Equal(m, Money.Parse(m.ToString())));

    [Fact]
    public void Allocate_AnyAmountAndParts_SumsToTotalAndStaysFair() =>
        Gen.Select(AnyMoney, Gen.Int[1, 50]).Sample((money, parts) =>
        {
            var shares = money.Allocate(parts);

            Assert.Equal(money.Cents, shares.Sum(s => s.Cents));                   // no cent lost or created
            Assert.True(shares.Max(s => s.Cents) - shares.Min(s => s.Cents) <= 1); // fair within one cent
        });
}
```

**Why:** two properties replace dozens of hand-picked examples, and the generator reaches edge cases (0, 1, huge) you would forget. Constrain generators to the valid domain (`Gen.Int[1, 50]`) instead of filtering with `Where`, which wastes iterations.

### Shrinking and reproducing a failure

When a property fails, CsCheck shrinks the input and prints a seed. A buggy `Allocate` that drops the remainder fails like this:

```text
CsCheck.CsCheckException : Set seed: "0000j8nqwJp3" or -e CsCheck_Seed=0000j8nqwJp3 to reproduce (0 shrinks, 67 skipped, 100 total).
(2, 8)
Assert.Equal() Failure: Expected: 2  Actual: 0
```

`(2, 8)` is the counterexample: 2 cents split 8 ways. Replay the exact case while you fix it, then pin the minimal case as a plain test:

```csharp
// Replay: pass the printed seed to the same property (CheckAllocation = the assertions above); remove once fixed
Gen.Select(AnyMoney, Gen.Int[1, 50]).Sample(CheckAllocation, seed: "0000j8nqwJp3");

// Regression: once shrunk, keep the minimal case as an ordinary example test
[Fact]
public void Allocate_TwoCentsEightWays_SumsToTwo() =>
    Assert.Equal(2, new Money(2, "USD").Allocate(8).Sum(s => s.Cents));
```

**Why:** a seed makes a random failure fully reproducible, and CI can replay with `-e CsCheck_Seed=<seed>` without code changes. The pinned example survives later generator changes, which would otherwise change what a seed produces.

### FsCheck.Xunit.v3 equivalent

```csharp
using FsCheck;
using FsCheck.Xunit;

namespace Orders.Tests;

public sealed class FsCheckMoneyTests
{
    [Property]
    public bool ParseToString_AnyMoney_RoundTrips(NonNegativeInt cents)
    {
        var money = new Money(cents.Get, "USD");
        return money == Money.Parse(money.ToString());
    }

    // Replay = "<seed>,<gamma>" copied from a failure report re-runs that exact case.
    [Property(Replay = "123456789,987654321")]
    public bool Allocate_AnyAmountAndParts_SumsToTotal(NonNegativeInt cents, PositiveInt parts) =>
        new Money(cents.Get, "USD").Allocate(parts.Get % 50 + 1).Sum(s => s.Cents) == cents.Get;
}
```

**Why:** FsCheck infers generators from parameter types (`NonNegativeInt`, `PositiveInt` constrain the domain). The trade-off is less explicit control than CsCheck's composed generators.

## 2. Aspire Integration Testing

`Aspire.Hosting.Testing` boots your real AppHost (all projects, containers and wiring) inside the test process. Use it for a FEW end-to-end smoke tests across services; keep feature tests on `WebApplicationFactory` + Testcontainers (faster, per service, full control of the DI container).

### Project setup

```bash
dotnet add package xunit.v3
dotnet add package Aspire.Hosting.Testing   # match the Aspire major used by the AppHost
dotnet add reference ../Shop.AppHost/Shop.AppHost.csproj
```

```xml
<!-- Shop.Tests.csproj: xUnit v3 test projects are executables -->
<PropertyGroup>
  <OutputType>Exe</OutputType>
  <TargetFramework>net10.0</TargetFramework>
</PropertyGroup>
<ItemGroup>
  <Using Include="Xunit" />
</ItemGroup>
```

```json
// global.json: on the .NET 10 SDK, `dotnet test` needs the Microsoft.Testing.Platform runner for xUnit v3
{
  "sdk": { "version": "10.0.100", "rollForward": "latestFeature" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

**Why:** the test project references the AppHost so the generated `Projects.Shop_AppHost` type resolves. Without the global.json opt-in, `dotnet test` fails with a Microsoft.Testing.Platform error on the .NET 10 SDK.

### AppHost (Aspire 17)

Aspire 17 marks `Aspire.AppHost.Sdk` obsolete (warning ASPIRE012). New AppHosts use `Microsoft.NET.Sdk` with explicit packages and path-based `AddDotnetProject`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <!-- Version="17.0.0" shown for the sake of the sample; with CPM it lives in Directory.Packages.props -->
    <PackageReference Include="Aspire.Hosting.AppHost" Version="17.0.0" />
    <PackageReference Include="Aspire.Hosting.Dotnet" Version="17.0.0" />
  </ItemGroup>
</Project>
```

```csharp
var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("api", "../Shop.Api/Shop.Api.csproj")
    .WithHttpHealthCheck("/health");

builder.Build().Run();
```

AppHosts still on the old SDK use `AddProject<Projects.Shop_Api>("api")`; the test code below is identical either way.

### Shared fixture: build, start, wait healthy

```csharp
using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace Shop.Tests;

public sealed class AppFixture : IAsyncLifetime
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(2);

    public DistributedApplication App { get; private set; } = null!;

    // xUnit v3: IAsyncLifetime members return ValueTask
    public async ValueTask InitializeAsync()
    {
        var ct = TestContext.Current.CancellationToken;

        var builder = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.Shop_AppHost>(ct);

        App = await builder.BuildAsync(ct).WaitAsync(StartupTimeout, ct);
        await App.StartAsync(ct).WaitAsync(StartupTimeout, ct);

        await App.ResourceNotifications
            .WaitForResourceHealthyAsync("api", ct)
            .WaitAsync(StartupTimeout, ct);
    }

    public async ValueTask DisposeAsync() => await App.DisposeAsync();
}
```

```csharp
using System.Net;
using Aspire.Hosting.Testing;

namespace Shop.Tests;

public sealed class SmokeTests(AppFixture fixture) : IClassFixture<AppFixture>
{
    [Fact]
    public async Task Ping_ApiIsHealthy_ReturnsPong()
    {
        var ct = TestContext.Current.CancellationToken;
        using var http = fixture.App.CreateHttpClient("api");

        using var response = await http.GetAsync("/ping", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("pong", await response.Content.ReadAsStringAsync(ct));
    }
}
```

**Why:** starting the whole app takes seconds to minutes, so one fixture per class (or an `ICollectionFixture` across classes) amortizes it. `WaitAsync(timeout, ct)` on every step turns a hung container pull into a clear failure instead of a stuck CI job. `WaitForResourceHealthyAsync` is only a meaningful signal when the resource has a health check (`WithHttpHealthCheck`). `TestContext.Current.CancellationToken` stops the work when the run is cancelled.

Notes:
- Resources with containers (Postgres, Redis) need Docker running, same as Testcontainers.
- xUnit does not capture the app's `ILogger` output; add `builder.Services.AddLogging(...)` with a test-output sink when debugging startup failures.
- Tests share one live app: give each test its own data (unique IDs) and never assume an empty database.

Verified API names (Aspire 17.0.0): `DistributedApplicationTestingBuilder.CreateAsync<TEntryPoint>(CancellationToken)`, `IDistributedApplicationTestingBuilder.BuildAsync(CancellationToken)`, `DistributedApplication.StartAsync`, `app.CreateHttpClient("resource")`, `app.ResourceNotifications.WaitForResourceHealthyAsync("resource", ct)`.

### Aspire testing vs WebApplicationFactory + Testcontainers

| Concern | WAF + Testcontainers (kit default) | Aspire testing |
|---|---|---|
| Scope | One service, in-process | Whole AppHost, multiple services |
| Startup cost | Containers you declare | Every resource in the AppHost |
| DI/config override | Full (`ConfigureTestServices`) | Limited; the app runs as the AppHost configures it |
| Catches | Handler, query, serialization bugs | Wiring: service discovery, env vars, startup order, health checks |
| How many | Most feature tests | A handful of smoke tests |

## 3. Benchmark Before Optimizing

Performance claims need numbers. Measure the baseline, change one thing, measure again. Never "optimize" a path on instinct.

```bash
dotnet new console -n Shop.Benchmarks
dotnet add Shop.Benchmarks package BenchmarkDotNet
dotnet add Shop.Benchmarks reference src/Shop.Api/Shop.Api.csproj
```

```csharp
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);

[MemoryDiagnoser]
public class ParseBenchmarks
{
    private const string Line = "USD 12345";

    [Benchmark(Baseline = true)]
    public string[] Split() => Line.Split(' ', 2);

    [Benchmark]
    public int Span()
    {
        var span = Line.AsSpan();
        return int.Parse(span[(span.IndexOf(' ') + 1)..]);
    }
}
```

```bash
dotnet run -c Release --project Shop.Benchmarks -- --filter "*ParseBenchmarks*"
dotnet run -c Release --project Shop.Benchmarks -- --filter "*" --job short   # quick local run
```

**Why:** `[MemoryDiagnoser]` adds allocations per operation (often the real win, not time); `Baseline = true` adds a ratio column. Debug builds give meaningless numbers, so always run `-c Release`.

Rules:
- Keep benchmarks in their own console project, never in the test project and never in the `dotnet test` run (minutes long, machine-dependent, non-deterministic). Run manually or in a separate optional CI job.
- Benchmark isolated code (parsers, serializers, mapping). For database or HTTP paths use load tests and traces.
- Do not assert on timings in tests; a slow CI box makes them flaky.

## Decision Guide

| Scenario | Approach |
|---|---|
| Parser/serializer with an inverse | Property test: round-trip |
| Money split, rounding, date math | Property test: invariant (sum preserved, bounds) |
| Property failed in CI | Replay with the printed seed, pin the shrunk case as a `[Fact]` |
| Feature endpoint + database | `WebApplicationFactory` + Testcontainers |
| "Do all services start and talk to each other?" | Aspire testing smoke test (few, shared fixture) |
| Need to override DI or fake an external API | `WebApplicationFactory`, not Aspire |
| "Is this faster / does it allocate less?" | BenchmarkDotNet in a separate project, Release |
| Need a timing guarantee | Benchmark and review results; no timing asserts in tests |
