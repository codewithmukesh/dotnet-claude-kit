---
alwaysApply: true
description: >
  NuGet rules: never write package versions from memory, match Microsoft.* and
  EF Core majors to the target framework, central package management.
---

# Package Management Rules

- **Never write a package version from memory.** Training data holds old 8.x/9.x versions. Resolve versions with `dotnet add package` or `dotnet package search <name>`.
- **Match `Microsoft.*`, `System.*` and EF Core majors to the target framework, as an exact version (never a floating `10.*`).** On `net10.0`, pin to the latest 10.x: plain `dotnet add package` now resolves 11.x, which requires `net11.0` and fails restore. Third-party packages: latest stable that supports your TFM.
- **Multi-project solutions use `Directory.Packages.props` with `ManagePackageVersionsCentrally`; `.csproj` files then carry no `Version=`.** One place to change, no drift.
- **Never downgrade a package or switch to a preview without a stated reason.**
- **Check licences before adding:** MediatR v13+, AutoMapper v15+, MassTransit v9+ and FluentAssertions v8+ are commercial or dual-licensed.

```bash
# DO: net10.0 project, keep EF Core on 10.x with an exact version
dotnet package search Microsoft.EntityFrameworkCore --exact-match    # note the newest 10.0.x
dotnet add package Microsoft.EntityFrameworkCore --version <newest 10.0.x>
dotnet add package Serilog.AspNetCore                                 # third-party: latest stable

# DON'T
dotnet add package Microsoft.EntityFrameworkCore       # on net10.0 this pulls 11.x
dotnet add package Microsoft.EntityFrameworkCore --version "10.0.*"  # floating, non-reproducible
dotnet add package Serilog.AspNetCore --version 8.0.0  # version from memory
```
