---
alwaysApply: true
description: >
  Hard security lines for .NET projects: no secrets in source, parameterized
  SQL, explicit auth on every endpoint, owner-scoped data access, trusted
  proxies only, rate-limited auth endpoints, HTTPS, explicit CORS, no PII in logs.
---

# Security Rules

- **Never put secrets in source, appsettings files or commits.** Use `dotnet user-secrets` locally and Key Vault or environment variables when deployed. Git history keeps secrets forever.
- **Never build SQL by string concatenation.** EF Core LINQ and `SqlQuery($"...")` interpolation are parameterized; `ExecuteSqlRaw` with `+` is not.
- **Every endpoint states its auth explicitly** (`RequirePermission(...)`, `RequireAuthorization(...)` or `AllowAnonymous()`). Relying on a global default hides who can call what.
- **Scope every by-id query on user-owned data to the caller, and answer another user's row with 404.** Take the owner from the token, never the request; a 403 confirms the ID exists. See the `resource-authorization` skill.
- **Behind a proxy, `UseForwardedHeaders()` runs first and trusts only `KnownProxies` / `KnownIPNetworks`.** Otherwise scheme, redirects and client IPs are wrong, or any client can spoof its IP.
- **Rate-limit login, token and password-reset endpoints per IP, and return 429 with `Retry-After`.** They are the brute-force target. See the `rate-limiting` skill.
- **HTTPS everywhere:** `UseHsts()` + `UseHttpsRedirection()` in production.
- **CORS lists explicit origins; never `AllowAnyOrigin()` in production.**
- **Never log PII or tokens at Information or above.** Log aggregators are widely readable; use IDs instead of emails and names.
- **Use the Data Protection API for encrypting data at rest; never write your own crypto.**
- **Validate all external input at the boundary** (FluentValidation or built-in validation) before it reaches handlers.

```csharp
// DO
var conn = builder.Configuration.GetConnectionString("Default");
var orders = await db.Database.SqlQuery<Order>($"SELECT * FROM orders WHERE id = {id}").ToListAsync(ct);
var mine = await db.Orders.Where(o => o.Id == id && o.OwnerId == user.Id).FirstOrDefaultAsync(ct);

// DON'T
var conn = "Server=prod;Password=hunter2";
db.Database.ExecuteSqlRaw("SELECT * FROM orders WHERE id = '" + id + "'");
```
