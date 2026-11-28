# EF Core 10 Reference

Deep material for `skills/ef-core/SKILL.md`. EF Core 10 shipped November 2025 (LTS, supported until 2028-11-10). It needs the .NET 10 SDK and runtime.

Sources (learn.microsoft.com, fetched 2026-11-28):
- What's new in EF Core 10: https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew
- Global query filters: https://learn.microsoft.com/en-us/ef/core/querying/filters
- What's new in EF Core 11: https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/whatsnew

Samples marked "verified" were compiled on net10.0 against Microsoft.EntityFrameworkCore 10.0.x and Npgsql.EntityFrameworkCore.PostgreSQL 10.0.x, and run against PostgreSQL 17 (Testcontainers). SQL Server behavior was checked with `ToQueryString()` only (no server).

## Package versions

EF Core 11 is the newest stable on NuGet. On a net10.0 project an unversioned `dotnet add package Microsoft.EntityFrameworkCore` resolves 11.x and fails ("incompatible with all frameworks"). Pin the newest 10.0.x exactly (find it with `dotnet package search <id> --exact-match`):

```bash
dotnet add package Microsoft.EntityFrameworkCore --version <newest 10.0.x>
dotnet add package Npgsql.EntityFrameworkCore.PostgreSQL --version <newest 10.0.x>
dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version <newest 10.0.x>
```

## Named query filters

```csharp
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ITenantAccessor tenant)
    : DbContext(options)
{
    private Guid CurrentTenantId => tenant.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>()
            .HasQueryFilter("SoftDelete", o => !o.IsDeleted)
            .HasQueryFilter("Tenant", o => o.TenantId == CurrentTenantId);
    }
}

db.Orders.IgnoreQueryFilters();                 // disables every filter
db.Orders.IgnoreQueryFilters(["SoftDelete"]);   // disables only the named ones
```

Verified SQL (PostgreSQL): default `WHERE NOT (o."IsDeleted") AND o."TenantId" = @ef_filter__CurrentTenantId`; with `["SoftDelete"]` ignored only the tenant predicate remains. With two tenants and one soft-deleted row the counts were 6 (default), 7 (soft delete ignored), 8 (all ignored).

Rules (from the filters page):
- A second plain `HasQueryFilter(...)` overwrites the first. Use names for more than one filter.
- Before EF 10, combine with `&&` in one filter; individual filters cannot be disabled then.
- Filters apply to the root entity of an inheritance hierarchy only.
- EF does not detect cycles between filters.
- Required navigations: `Include` of a required navigation whose target is filtered out uses `INNER JOIN` and drops the parent. Make the navigation optional (`IsRequired(false)`) or put matching filters on both entities.
- Per-context values (tenant id) must come from a member of the context. The filter expression is part of the cached model, so a static or outside field is evaluated once at model build. Verified: with a filter on `TenantHolder.Current` (static), a second context created after changing it still queried the first value.
- In an `IEntityTypeConfiguration<T>` there is no context instance. Either define the filter in `OnModelCreating`, or use the docs' workaround of a dummy `_context` field in the configuration class.

## LeftJoin and RightJoin

.NET 10 adds `LeftJoin` and `RightJoin` to LINQ; EF Core 10 translates them. Method syntax only, no query-syntax form.

```csharp
var left = db.Customers.LeftJoin(db.Regions, c => c.RegionId, r => r.Id,
    (c, r) => new { c.Name, Region = r!.Name ?? "[NONE]" });

var right = db.Customers.RightJoin(db.Regions, c => c.RegionId, r => r.Id,
    (c, r) => new { Customer = c!.Name, Region = r.Name });
```

Verified SQL (PostgreSQL): `LEFT JOIN "Regions" AS r ON c."RegionId" = r."Id"` with `COALESCE(r."Name", '[NONE]')`, and `RIGHT JOIN`. The right join returned the orphan region with a null customer. In the lambda the nullable side needs `!` or `?.` under nullable reference types.

## Complex types

Complex types have no identity and value semantics. Relational mapping: columns in the owner's table (table splitting), or one JSON column via `ToJson()`.

```csharp
public sealed record Address(string Street, string City);
public struct GeoPoint { public double Lat { get; set; } public double Lon { get; set; } }

builder.ComplexProperty(o => o.ShippingAddress);                 // ShippingAddress_Street, ShippingAddress_City
builder.ComplexProperty(o => o.BillingAddress, b => b.ToJson()); // Address? as one json(b) column
builder.ComplexProperty(o => o.Meta, b => b.ToJson());
builder.ComplexProperty(o => o.Location);                        // struct: Location_Lat, Location_Lon
```

Verified on PostgreSQL: table splitting and struct columns (`o."Location_Lat" > @lat`), JSON column filter (`CAST(o."Meta" ->> 'Views' AS integer) > @views`), null optional JSON value round trip, and bulk JSON update (below).

From the docs:
- Optional complex types are new in EF 10 and need at least one required property on the type.
- Collections inside a type need JSON mapping; collections of structs are not supported.
- Complex types compare by content in LINQ and assign by copy (`customer.BillingAddress = customer.ShippingAddress` works). Owned entities compare by identity and that assignment throws.
- `ExecuteUpdateAsync` works on complex-type and JSON properties, not on owned entities.
- Prefer complex types over owned types for table splitting and JSON. Existing owned mappings should be migrated.
- Records work as complex types (verified).

```csharp
await db.Orders.ExecuteUpdateAsync(s => s.SetProperty(o => o.Meta.Views, o => o.Meta.Views + 1), ct);
```

On SQL Server 2025 this becomes `[Details].modify('$.Views', JSON_VALUE(... RETURNING int) + 1)` (docs). On PostgreSQL it updated 6 rows without error (verified); the generated SQL was not inspected.

## ExecuteUpdateAsync with a regular lambda

Before EF 10 the setters argument was an expression tree, so conditional setters needed hand-built `Expression` code. Now it is a normal lambda:

```csharp
await db.Orders.Where(o => o.Id == id).ExecuteUpdateAsync(s =>
{
    s.SetProperty(o => o.UpdatedAt, clock.GetUtcNow());
    if (newName is not null)
    {
        s.SetProperty(o => o.CustomerName, newName);
    }
}, ct);
```

Verified: both branches ran (1 row each). Capture values like `clock.GetUtcNow()` as usual; they become parameters.

## Parameterized collections

`ids.Contains(x.Id)` is a parameterized collection. Translation is provider specific:

| Provider | Default in EF 10 | Source |
|----------|------------------|--------|
| SQL Server | One scalar parameter per item, padded in size steps (8 items sent as 10 parameters, extra ones repeat the last value) | docs, plus verified with `ToQueryString()` (8 ids became `@ids1..@ids10`) |
| PostgreSQL (Npgsql) | One array parameter: `o."Id" = ANY (@ids)` | verified |

Per query:

```csharp
db.Orders.Where(o => EF.Constant(ids).Contains(o.Id));  // inline constants (docs); logged as ? by default in EF 10
db.Orders.Where(o => EF.Parameter(ids).Contains(o.Id)); // force a single parameter; on SQL Server became one OPENJSON parameter (verified)
```

Globally (SQL Server shown; the enum values `Constant`, `Parameter`, `MultipleParameters` were verified):

```csharp
options.UseSqlServer(cs, o => o.UseParameterizedCollectionMode(ParameterTranslationMode.Constant));
```

When to change it: `Constant` for small, stable sets where the planner benefits from the values; `Parameter` (JSON/array) for very large lists. Keep the default otherwise. Caveat seen while testing: configure the mode once per app; two option sets that differ only by this mode inside one process shared a service provider and ignored the second setting.

## Split query ordering fix

EF 10 adds the key to the `ORDER BY` inside the subquery used by `AsSplitQuery()` with `Take`, so the split queries agree on which parents were picked. Still add your own total order (`OrderBy(...).ThenBy(o => o.Id)`) when paging with split queries.

## SQL Server specific (compile-checked only, no SQL Server instance run)

Requires Azure SQL, or `UseAzureSql`, or compatibility level 170 for the JSON items.

- **json type**: with SQL Server 2025 / Azure SQL, EF 10 maps JSON-mapped complex types and primitive collections (`string[] Tags`) to the native `json` type, and `nvarchar` JSON columns change to `json` in the first migration. Opt out by setting the column type to `nvarchar(max)` or a lower compatibility level.
- **vector search**: property type `SqlVector<float>` with `[Column(TypeName = "vector(1536)")]`, query with `EF.Functions.VectorDistance("cosine", b.Embedding, sqlVector)` in `OrderBy(...).Take(n)`. Exact (kNN) search. Generate embeddings with `IEmbeddingGenerator` from `Microsoft.Extensions.AI`.
- **named default constraints**: `HasDefaultValueSql("GETDATE()", "DF_Post_CreatedDate")` or `modelBuilder.UseNamedDefaultConstraints()`. If you already have migrations, the next one renames every default constraint.

## Security improvements in EF 10

- Inlined constants (`EF.Constant`) are redacted as `?` in logs unless `EnableSensitiveDataLogging` is on.
- An analyzer warns on string concatenation inside `FromSqlRaw`. Use `FromSql` (interpolated, parameterized) instead.

## Tracking, split queries, pagination (not EF 10 specific)

- Projection to a DTO, `AsNoTracking()` and `AsNoTrackingWithIdentityResolution()`: verified on net10.0 (identity resolution returned 6 orders with 12 items).
- `AsSplitQuery()` and `UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)` on `NpgsqlDbContextOptionsBuilder`: verified. `AsSingleQuery()` opts back out.
- Keyset pagination with a `(CreatedAt, Id)` tiebreaker: verified against seeded rows containing duplicate `CreatedAt` values. Three pages of 2 returned 6 distinct ids. `Guid.CompareTo` translated on Npgsql (`o."Id" < '...'`). Provider caveat: SQL Server orders `uniqueidentifier` differently from .NET, which is fine because the comparison runs in SQL, but use a sequential or integer key if you want the cursor to be human-readable. Tuple comparison is not translated, so spell out the `OR` form.

## EF Core 11 (net11.0)

From "What's new in EF Core 11". The page described the release as "in development" when fetched, so re-check names against it before relying on them. `FullJoin` was compiled and its SQL inspected on net11.0 with EF Core 11.0.0 and Npgsql 11.0.0; everything else below is documented but not run.

- **`FullJoin`** (.NET 11 LINQ operator): `db.Customers.FullJoin(db.Orders, c => c.Id, o => o.CustomerId, (c, o) => new { Customer = c, Order = o })` becomes `FULL JOIN` (verified).
- **`MaxBy` / `MinBy`** (and async forms): `await db.Blogs.MaxByAsync(b => b.Posts.Count())` becomes `ORDER BY ... DESC` with top 1 (compiled only).
- **Complex types**: allowed with TPT/TPC inheritance, configurable via `Property(e => e.Details.Description)`, and keys or indexes on nested properties (`HasIndex(c => c.Address.PostalCode)`).
- **Cheaper SQL**: pruned to-one joins in split queries and fewer redundant `ORDER BY` columns.
- **Tooling**: `dotnet ef database update <name> --add` (scaffold, compile and apply in one step), `.config/dotnet-ef.json` defaults, `--context "*"` for migration commands.
- **Migrations**: `ExcludeForeignKeyFromMigrations()` keeps the relationship in the model without the database constraint.
- **SQL Server 11 items**: `VectorSearch()` approximate search with a vector index (experimental in SQL Server), vector columns no longer selected by default, full-text catalog/index in the model, `EF.Functions.JsonContains`/`JsonPathExists`. `UseSqlServer` now defaults to compatibility level 160.
