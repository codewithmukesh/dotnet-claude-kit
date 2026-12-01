---
alwaysApply: true
description: >
  Hard security lines for .NET projects: no secrets in source, parameterized
  SQL, explicit auth on every endpoint, HTTPS, explicit CORS, no PII in logs.
---

# Security Rules

- **Never put secrets in source, appsettings files or commits.** Use `dotnet user-secrets` locally and Key Vault or environment variables when deployed. Git history keeps secrets forever.
- **Never build SQL by string concatenation.** EF Core LINQ and `SqlQuery($"...")` interpolation are parameterized; `ExecuteSqlRaw` with `+` is not.
- **Every endpoint states its auth explicitly** (`RequirePermission(...)`, `RequireAuthorization(...)` or `AllowAnonymous()`). Relying on a global default hides who can call what.
- **HTTPS everywhere:** `UseHsts()` + `UseHttpsRedirection()` in production.
- **CORS lists explicit origins; never `AllowAnyOrigin()` in production.**
- **Never log PII or tokens at Information or above.** Log aggregators are widely readable; use IDs instead of emails and names.
- **Use the Data Protection API for encrypting data at rest; never write your own crypto.**
- **Validate all external input at the boundary** (FluentValidation or built-in validation) before it reaches handlers.

```csharp
// DO
var conn = builder.Configuration.GetConnectionString("Default");
var orders = await db.Database.SqlQuery<Order>($"SELECT * FROM orders WHERE id = {id}").ToListAsync(ct);

// DON'T
var conn = "Server=prod;Password=hunter2";
db.Database.ExecuteSqlRaw("SELECT * FROM orders WHERE id = '" + id + "'");
```
