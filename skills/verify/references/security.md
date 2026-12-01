# /verify security — Procedure and Layer Reference

Loaded by `/verify security`. Part 1 is the procedure; part 2 holds detection
patterns, OWASP Top 10:2025 mappings, and remediation examples per layer.

## Part 1: Procedure

A defense-in-depth static scan across 7 layers. A project with zero CVEs can
still have hardcoded secrets, SQL injection, and missing auth; each layer catches
a different class. Findings map to OWASP Top 10:2025 and are rated
Critical/High/Medium/Low by exploitability, impact, and exposure.

**Honesty rule:** this is static analysis, not a penetration test. It misses
business-logic flaws, complex authorization bypasses, and runtime-only
vulnerabilities. Every report says so.

### Step 1: Choose layers

| Scenario | Layers |
|----------|--------|
| Pre-release gate / pentest prep / incident / quarterly | All 7 |
| After dependency update | 1 |
| New endpoint added or public API exposure | 3, 4, 5, 7 |
| Deploying behind a proxy, load balancer or new ingress | 5, 7 |
| Auth system changes | 4, 7 |
| Config file changes | 2 |
| Logging changes | 6 |
| Internal-only service | 1, 2, 3 |

### Step 2: Execute the layers

For deep auth and secrets review, also load the
`authentication` and `configuration` skills. Layer 4's object-level checks use
`resource-authorization`, layer 5 uses `api-hardening`, layer 7 uses
`rate-limiting`.

| # | Layer | OWASP 2025 | Method |
|---|-------|-----------|--------|
| 1 | Package vulnerabilities | A03 Supply Chain | `dotnet list package --vulnerable --include-transitive` |
| 2 | Secrets detection | n/a | Pattern scan over .cs/.json/.yml/.xml/.config |
| 3 | OWASP code patterns | A05 Injection, A08 Integrity, A04 Crypto, A01 Access Control | Source scan: raw SQL, `Html.Raw`, `BinaryFormatter`, MD5/SHA1, IDOR |
| 4 | Auth configuration | A07 Authentication, A01 Access Control | `get_endpoint_map`: flag `unmarked` endpoints; then JWT validation settings |
| 5 | Transport and hardening | A02 Misconfiguration | CORS, HSTS, forwarded headers trust, security headers, body limits, detailed errors |
| 6 | Data protection | A04 Crypto, A09 Logging & Alerting | PII in logs, over-broad responses, plaintext sensitive storage |
| 7 | Rate limiting | A06 Insecure Design, A07 Authentication | No limiter, auth endpoints unthrottled, shared bucket, 503 without `Retry-After` |

### Step 3: Rate with context

Severity must match actual risk; over-classification buries the real Critical.
Test-fixture "secrets" and appsettings.Development.json values are INFO, not HIGH.
A missing XML comment is never a security finding. Reserve Critical for
exploitable-now issues: injection on public endpoints, exposed production secrets,
auth bypass.

### Step 4: Report

Each finding: `[SEVERITY] file:line - title`, OWASP category, what is wrong, impact,
and remediation code (before/after). Use the summary and per-layer tables from the
template below, prefixed with the static-analysis disclaimer.

## Part 2: Layer Reference

## Layer 1: Package Vulnerabilities — A03:2025 Software Supply Chain Failures

```bash
dotnet list package --vulnerable --include-transitive
```

Severity mapping:

| Severity | CVSS | Typical impact |
|----------|------|----------------|
| Critical | 9.0-10.0 | Remote code execution, authentication bypass |
| High | 7.0-8.9 | Privilege escalation, data exposure |
| Medium | 4.0-6.9 | Denial of service, information disclosure |
| Low | 0.1-3.9 | Minor information leakage |

Remediation: bump to the patched version. If no patch exists, document the risk
and apply compensating controls.

## Layer 2: Secrets Detection

Scan `.cs`, `.json`, `.yml`, `.yaml`, `.xml`, `.config` files.

```
HIGH-CONFIDENCE PATTERNS (almost always a real secret):
- "Password=" / "Pwd=" in connection strings outside appsettings.Development.json
- "Bearer " followed by a base64 token in source code
- "-----BEGIN PRIVATE KEY-----" / "-----BEGIN RSA PRIVATE KEY-----"
- AWS: "AKIA" + 16 alphanumeric characters
- Azure Storage/Service Bus key patterns

MEDIUM-CONFIDENCE (need context):
- "ApiKey"/"Secret"/"Token" variables with string literal assignments
- Base64 strings > 40 chars in source
- Connection strings with server addresses in non-Development config

FALSE-POSITIVE INDICATORS (skip):
- appsettings.Development.json values (dev-only)
- Placeholders: "your-key-here", "changeme", "TODO", empty strings
- Test fixtures with obviously fake values
- "UserSecretsId" in .csproj (that's the fix, not the problem)
```

```csharp
// BAD — hardcoded connection string
var connectionString = "Server=prod-db;Database=Orders;User=admin;Password=S3cret!";

// GOOD — configuration; secrets live in user-secrets (dev) or Key Vault/env (prod)
var connectionString = builder.Configuration.GetConnectionString("OrdersDb");
```

## Layer 3: OWASP Code Patterns

Mapped to the OWASP Top 10:2025 taxonomy.

```
A05:2025 — Injection (SQL)
  Detect: string concatenation in SQL, raw SQL with user input
  Pattern: FromSqlRaw($"SELECT * FROM Orders WHERE Id = '{userInput}'")
  Fix: FromSqlInterpolated($"... WHERE Id = {userInput}") — parameterized —
       or LINQ / EF.Functions.Like

A05:2025 — Injection (XSS)
  Detect: raw HTML output without encoding in Razor/Blazor
  Pattern: @Html.Raw(userInput)
  Fix: Razor's default encoding (@userInput) or explicit sanitization

A08:2025 — Software or Data Integrity Failures (insecure deserialization)
  Detect: BinaryFormatter, JsonConvert with TypeNameHandling.All
  Fix: System.Text.Json (no type-name handling by default);
       if Newtonsoft required: TypeNameHandling.None + explicit converters

A04:2025 — Cryptographic Failures
  Detect: MD5/SHA1 for security purposes, ECB mode, hardcoded keys
  Fix: SHA256 minimum; HMACSHA256 for authentication; AES-GCM for encryption;
       Rfc2898DeriveBytes for password-derived keys

A01:2025 — Broken Access Control (IDOR)
  Detect: endpoints using user-supplied IDs without ownership verification
  Pattern: GET /orders/{id} returns any order regardless of owner
  Fix: ownership check — where o.Id == id && o.CustomerId == currentUser.Id
```

## Layer 4: Auth Configuration — A07:2025 Authentication Failures / A01:2025 Broken Access Control

```
CHECKLIST:
1. All endpoints have explicit auth attributes
   - find_references("AllowAnonymous") — list deliberately public endpoints
   - find_references("Authorize") — list protected endpoints
   - Gap: endpoints with neither (behavior depends on ambient global config)

2. JWT validation is strict
   - ValidateIssuer / ValidateAudience / ValidateLifetime /
     ValidateIssuerSigningKey — all true
   - ClockSkew: 1 minute max (the 5-minute default is too generous)

3. Policies are specific
   - BAD: bare [Authorize] — only checks "is authenticated"
   - GOOD: [Authorize(Policy = "OrderAdmin")] — role/claim-based

4. No bypass patterns
   - UseAuthentication() before UseAuthorization()
   - No global AllowAnonymous accidentally opening everything
   - API key validation in middleware, not per-controller

5. Object-level authorization (IDOR, OWASP API1)
   - Every by-id query/update/delete on user-owned data includes the owner
     (or tenant) predicate, or the entity has a named owner/tenant filter
   - FindAsync(id) / FirstOrDefaultAsync(x => x.Id == id) on owned data with no
     owner check: HIGH
   - Owner taken from the route, query or body instead of the token: HIGH
   - Another user's row answered with 403 instead of 404: MEDIUM (enumeration)
   - Bare IgnoreQueryFilters() outside an admin path: HIGH
   - An integration test where user B requests user A's resource exists
```

```csharp
// BAD — weak validation: anyone can issue tokens, expired tokens accepted
options.TokenValidationParameters = new()
{
    ValidateIssuer = false,
    ValidateAudience = false,
    ValidateLifetime = false,
    IssuerSigningKey = new SymmetricSecurityKey("short-key"u8.ToArray()) // < 256 bits
};

// GOOD — validate everything, strict skew, 256-bit+ key from configuration
options.TokenValidationParameters = new()
{
    ValidateIssuer = true,
    ValidIssuer = builder.Configuration["Jwt:Issuer"],
    ValidateAudience = true,
    ValidAudience = builder.Configuration["Jwt:Audience"],
    ValidateLifetime = true,
    ClockSkew = TimeSpan.FromMinutes(1),
    ValidateIssuerSigningKey = true,
    IssuerSigningKey = new SymmetricSecurityKey(
        Convert.FromBase64String(builder.Configuration["Jwt:Key"]!))
};
```

## Layer 5: Transport and Hardening — A02:2025 Security Misconfiguration

```csharp
// CRITICAL — wildcard origin with credentials (browsers block the combo,
// but it signals a misunderstanding of CORS)
policy.AllowAnyOrigin().AllowCredentials();

// HIGH — wildcard origin: any website can read API responses.
// Acceptable ONLY for truly public data feeds.
policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();

// GOOD — explicit origins, methods, and headers from configuration
policy.WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()!)
      .AllowCredentials()
      .WithMethods("GET", "POST", "PUT", "DELETE")
      .WithHeaders("Content-Type", "Authorization");
```

Also check: exposed headers leaking internals, overly broad methods, and
dev-vs-prod policy separation.

```
CHECKS (details and fixes: api-hardening skill):
1. Forwarded headers behind a proxy
   - UseForwardedHeaders() runs before HSTS, auth and the rate limiter
   - KnownProxies / KnownIPNetworks list the real proxy; trust cleared with
     nothing added back = HIGH (any client spoofs its IP)
   - KnownNetworks / HttpOverrides.IPNetwork = obsolete (ASPDEPR005): LOW
2. HSTS: UseHsts() outside Development only; HTTPS enforced at app or ingress
3. Detailed errors: UseDeveloperExceptionPage() outside Development, or
   exception messages / stack traces in ProblemDetails = HIGH
4. Body limits: Kestrel MaxRequestBodySize raised globally for one upload =
   MEDIUM; upload endpoints carry their own RequestSizeLimit
5. Security headers on responses: X-Content-Type-Options nosniff,
   X-Frame-Options or CSP frame-ancestors, Referrer-Policy
```

## Layer 6: Data Protection — A04:2025 Cryptographic Failures / A09:2025 Logging & Alerting Failures

```
CHECKS:
1. PII in logs — email, phone, SSN, card numbers in log statements
   Rule: log identifiers (IDs), not identity data
2. Over-broad responses — returning full entities (password hash included)
   Fix: response DTOs that exclude sensitive fields
3. Sensitive data stored plaintext — API keys, tokens in the database
   Fix: IDataProtector before storage; never roll your own encryption
4. Secrets in appsettings.json
   Fix: user secrets (dev), Key Vault / environment variables (prod)
```

```csharp
// BAD — PII in logs
logger.LogInformation("Order placed by {Email} for {CreditCard}",
    order.CustomerEmail, order.PaymentCard);

// GOOD — identifiers only
logger.LogInformation("Order {OrderId} placed by customer {CustomerId}",
    order.Id, order.CustomerId);
```

## Layer 7: Rate Limiting — A06:2025 Insecure Design / A07:2025 Authentication Failures

```
CHECKS (details and fixes: rate-limiting skill):
1. AddRateLimiter + UseRateLimiter present on any internet-facing API
2. Login, token, password reset and sign-up endpoints carry a strict,
   IP-partitioned policy: missing = HIGH (brute force, credential stuffing)
3. Partitions are per user / per IP; one shared AddFixedWindowLimiter bucket
   for the whole API = MEDIUM (one client locks everyone out)
4. RejectionStatusCode = 429 and Retry-After written in OnRejected; default
   503 = LOW
5. UseRateLimiter after UseForwardedHeaders and UseAuthentication
6. Multi-instance deployments: limits divided per instance or enforced at
   the gateway; note in the report that in-memory limits multiply by instance count
```

## Finding Format and Report Template

Each finding: `#### [SEVERITY] File:Line — Title` with OWASP category,
description, impact, and remediation (code before/after). Never "fix this" —
always the specific change.

```markdown
## Security Scan Report

**Project:** MyApp | **Date:** 2026-03-04 | **Scanner:** Claude (static analysis)

> This is a static analysis scan. It catches known patterns but does not replace
> penetration testing, dynamic analysis, or threat modeling.

### Summary

| Severity | Count |
|----------|-------|
| Critical | 0 |
| High | 2 |
| Medium | 3 |
| Low | 1 |

### Findings

#### [HIGH] src/Orders/Features/SearchOrders.cs:34 — SQL Injection (A05:2025)
Current: FromSqlRaw($"SELECT * FROM Orders WHERE Name LIKE '%{search}%'")
Impact: attacker can read/modify/delete any data in the database.
Fix: db.Orders.Where(o => EF.Functions.Like(o.Name, $"%{search}%"))

#### [HIGH] src/Api/Program.cs:12 — Missing authorization on DELETE endpoint (A01:2025)
...

### Layer Results

| Layer | Status | Findings |
|-------|--------|----------|
| 1. Package Vulnerabilities | PASS | 0 CVEs |
| 2. Secrets Detection | PASS | No hardcoded secrets |
| 3. OWASP Code Patterns | FAIL | 1 SQL injection, 1 insecure deserialization |
| 4. Auth Configuration | WARN | 2 endpoints missing explicit auth |
| 5. CORS Configuration | PASS | Origins properly restricted |
| 6. Data Protection | WARN | PII found in 2 log statements |
```
