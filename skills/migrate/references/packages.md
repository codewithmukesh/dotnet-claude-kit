# /migrate packages — Dependency Health Reference

Loaded by `/migrate packages` (and Flow C). A three-layer dependency health report
plus a safe update procedure.

1. **Inventory**: every `PackageReference` per project, with TFMs and central
   package management awareness, via the `get_nuget_packages` MCP tool (no network).
2. **Staleness and vulnerabilities**: current vs latest stable, and known CVEs.
3. **License screen**: flags packages that moved to commercial licenses so a blind
   "update all" does not change your legal position.

The output is one prioritized table: vulnerabilities first, license traps second,
staleness last, with an action per row.

## Step 1: Inventory (MCP, no network)

```
get_nuget_packages()                          -- whole solution
get_nuget_packages(projectFilter: "Api")      -- or one project
```

Returns per-project `{Name, TargetFramework, Cpm, Packages: [{Id, Version}]}`. With
`Cpm: true`, updates belong in `Directory.Packages.props`, not the csproj. Flag mixed
TFMs across projects.

## Step 2: Staleness and vulnerabilities (CLI)

```bash
dotnet list package --outdated
dotnet list package --vulnerable --include-transitive
```

Both need a successful restore first. Fix a failing restore before auditing; a
broken lock state makes version output unreliable.

## Step 3: Target-framework ceiling (read before updating anything)

"Latest stable" is not always installable. Today `dotnet add package` without a
version, and `dotnet list package --outdated`, can resolve `11.0.0` for
`Microsoft.*`, `System.*`, and EF Core packages, which need `net11.0`.

- **On a `net10.0` project, `Microsoft.*`, `System.*`, `Microsoft.EntityFrameworkCore.*`
  and `Microsoft.Extensions.*` stay on the latest 10.x.** Check NuGet for the newest
  10.x, pin that version explicitly, and keep the whole family on the same one.
- Treat any `11.x` suggestion for those families as "needs a TFM upgrade" (see
  `/migrate` Flow B), not as an update.
- Third-party packages: latest stable that supports the project's TFM.

## Step 4: License screen

Check the inventory against the known commercial moves (rationale in
`knowledge/package-recommendations.md`):

| Package | Commercial from | Free alternative |
|---|---|---|
| MediatR | v13+ (Lucky Penny, RPL) | `Mediator` (martinothamar), source-generated, MIT |
| AutoMapper | v15+ (Lucky Penny) | Manual mapping (kit default) or Mapperly (MIT) |
| MassTransit | v9+ (v8 is Apache; patches end 2026, then EOL) | Stay on v8 short-term; in-process events via a built-in outbox; brokers via Azure Service Bus / RabbitMQ clients |
| FluentAssertions | v8+ (v7 stays Apache, frozen) | xUnit built-in `Assert` (kit default), Shouldly, AwesomeAssertions |

A LICENSE flag fires when the project is on the free major and a naive "update all"
would cross the boundary. That is the trap this step exists for. Moving off MediatR:
follow `knowledge/mediatr-to-mediator-migration.md`.

## Step 5: Report

| Priority | Meaning | Action |
|---|---|---|
| VULNERABLE | Known CVE in current version | Update now, test, deploy |
| LICENSE | Next major crosses a commercial boundary | Pin below the boundary or plan a migration |
| TFM-BLOCKED | Newer version needs a newer TFM (for example 11.x on net10.0) | Do not update; schedule a framework upgrade |
| MAJOR | Behind a major (breaking changes likely) | One at a time, release notes first |
| MINOR/PATCH | Routine drift | Batch patches; minors one at a time |

## Step 6: Act (optional)

1. **Categorize**: patch (batch-safe), minor (one at a time), major (one at a time, release notes first).
2. **Update incrementally**: one package, then `dotnet build && dotnet test` before the next. Batched updates make failures unattributable. Never batch majors.
3. **Check fit**: consult `knowledge/package-recommendations.md` before adding packages; prefer built-in .NET alternatives.
4. **Rollback**: git revert the package bump; never downgrade other packages to compensate.

MCP tools used: `get_nuget_packages` (inventory, CPM, TFM audit) and
`get_diagnostics` (confirm a clean compile after updates).

## Example

```
User: /migrate packages

Claude: 3 projects, CPM enabled (Directory.Packages.props), all net10.0.

  | Package                       | Current | Latest  | Priority    | Action                       |
  |-------------------------------|---------|---------|-------------|------------------------------|
  | System.Text.Json (trans.)     | 10.0.2  | 10.0.10 | VULNERABLE  | Update now                   |
  | MassTransit                   | 8.3.0   | 9.1.2   | LICENSE     | v9 is commercial; stay on v8 |
  | Microsoft.EntityFrameworkCore | 10.0.2  | 11.0.0  | TFM-BLOCKED | Take the latest 10.x instead |
  | Serilog.AspNetCore            | 9.0.0   | 10.0.0  | MAJOR       | Update alone, check sinks    |
  | FluentValidation              | 12.0.1  | 12.1.1  | PATCH       | Batch with other patches     |

  Apply these one at a time?
```
