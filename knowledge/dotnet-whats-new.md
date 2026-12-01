# What's New in .NET 10 and .NET 11

> Last updated: 2026-11-28 — .NET 10 LTS (baseline), .NET 11 GA (2026-11-10)

## Support Status

| Release | Type | Latest (2026-11) | End of support |
|---------|------|------------------|----------------|
| .NET 8 | LTS | — | **Ended 2026-11-10** |
| .NET 9 | STS | — | **Ended 2026-11-10** |
| .NET 10 | LTS | 10.0.15 / SDK 10.0.404 (2026-11-10) | 2028-11-14 |
| .NET 11 | STS | GA 2026-11-10 (SDK 11.0.100) | 2028-11-14 |

Anything still on .NET 8 or 9 no longer gets security patches. Upgrade it (see `skills/migrate`).

## When to Move to .NET 11

- **Default: stay on `net10.0` (LTS) for production.** The kit's templates and skills target it.
- **Move to `net11.0` when** you need C# 15 unions or runtime async, and you can upgrade again within two years (.NET 11 is STS and its support ends on the same date as .NET 10's).
- Pick one TFM per solution. Generate C# 15 code only when the project targets `net11.0`.

## C# 14 (.NET 10 — kit baseline)

- **Extension members** — `extension(...)` blocks with extension properties and static members
- **`field` keyword** — access the compiler-generated backing field in accessors
- **Null-conditional assignment** — `customer?.Name = "x";`
- **`nameof` on unbound generics** — `nameof(List<>)`
- **Implicit span conversions** — first-class `Span<T>`/`ReadOnlySpan<T>` conversions
- **Lambda parameter modifiers** — `(ref int x) => ...` without explicit types
- **Partial constructors and events**, **user-defined compound assignment operators**

```csharp
public static class StringExtensions
{
    extension(string value)
    {
        public bool IsBlank => string.IsNullOrWhiteSpace(value);
        public string Truncate(int max) => value.Length <= max ? value : value[..max] + "...";
    }
}
```

## .NET 10 Runtime & Libraries

### ASP.NET Core 10
- **Built-in Minimal API validation** — `builder.Services.AddValidation()`
- **OpenAPI 3.1 by default** — `AddOpenApi()` replaces Swashbuckle
- **`TypedResults.ServerSentEvents`** — first-class SSE
- **Passkeys in Identity**

### EF Core 10
- **Named query filters** — multiple filters per entity, toggled by name
- **`LeftJoin` / `RightJoin`** LINQ operators
- **Complex types mapped to JSON**
- **`ExecuteUpdateAsync` with a plain lambda** — no expression-tree builder for conditional updates

### SDK 10
- **`.slnx` is the default solution format**
- **`dotnet tool exec` / `dnx`** — run tools without installing
- **File-based apps** — `dotnet run app.cs`

### Aspire
- **Aspire 17.0.0** (2026-11-17), requires .NET 10. Now just "Aspire". `Aspire.AppHost.Sdk`, `AddProject<T>` and `AddCSharpApp` are deprecated in 17.0 (ASPIRE012); use a `Microsoft.NET.Sdk` AppHost with `AddDotnetProject` and start it with `aspire run`. See `skills/aspire`.

## .NET 11 (GA 2026-11-10, STS)

### C# 15 (default for `net11.0`)
- **Union types** — `union Pet(Cat, Dog, Bird);` with exhaustive `switch`
- **`closed` modifier** — closed hierarchies fixed at compile time
- **Extension indexers** — indexers in `extension` blocks
- **Collection expression arguments** — `[with(capacity: 16), .. values]`
- **Labeled `break` / `continue`**
- See `skills/modern-csharp` for BAD/GOOD examples.

### Runtime and libraries
- **Runtime async on by default** for `net11.0`
- **Zstandard compression**, **`Decimal32/64/128`**, **LINQ `FullJoin`**
- **System.Text.Json support for C# unions**
- **Async validation in DataAnnotations**
- **File-based apps `#:include`**

### ASP.NET Core 11 and EF Core 11
- ASP.NET Core 11 supports OpenAPI 3.2 and async validation for Minimal APIs.
- EF Core 11 adds `FullJoin` and `MaxBy`/`MinBy` translation. Check the EF Core 11 release notes before relying on details.

## Key NuGet Ecosystem Updates

Resolve versions with `dotnet add package` (never from memory). Notable licensing:

| Package | Notes |
|---------|-------|
| Mediator (martinothamar) | Kit default mediator — source-generated, MIT, Native AOT compatible |
| MediatR | v13+ dual licensed (RPL or commercial; free community tier under $5M revenue) |
| AutoMapper | v15+ dual licensed, same terms |
| MassTransit | v9 is commercial; v8 Apache 2.0 |
| FluentAssertions | v8+ commercial; use AwesomeAssertions (fork) or plain xUnit asserts |
| Wolverine | Not recommended by the kit; messaging defaults to a built-in per-module outbox (`messaging` skill) |
| FluentValidation, Serilog.AspNetCore, xunit.v3, Testcontainers, Polly | Use latest stable |

## Migration Notes

- 9 → 10: see `knowledge/breaking-changes.md` and `skills/migrate` (Flow B).
- 10 → 11: bump `TargetFramework` to `net11.0` and the SDK to 11.0.100. Read the official [breaking changes in .NET 11](https://learn.microsoft.com/en-us/dotnet/core/compatibility/11) first.
