---
name: resource-authorization
description: >
  Resource-based authorization for ASP.NET Core 10 APIs, so each user only
  reaches their own data (IDOR / broken object level authorization). Owner
  filters on by-id queries, ICurrentUser, AuthorizationHandler<TRequirement,
  TResource> for shared access, EF Core 10 named query filters for owner and
  tenant scoping, 404 instead of 403, and the user-A-reads-user-B test. Use for
  "IDOR", "owner check", "users see other users' data", "resource-based
  authorization", "tenant isolation". Do NOT use for login, JWT or role
  policies (use authentication).
---

# Resource Authorization

## Core Principles

1. **Signed in is not the same as allowed to see this row.** `RequireAuthorization()` runs before the resource is loaded, so it can only say who the caller is. Every by-id read and write must also prove the row belongs to them. Missing this is OWASP API1 (broken object level authorization), the most common API vulnerability.
2. **Scope in the query, not after the load.** `Where(o => o.Id == id && o.OwnerId == user.Id)` is one round trip and leaves nothing to forget. A check written after `FindAsync` is a line someone deletes in a refactor.
3. **Another user's resource is a 404, not a 403.** A 403 confirms the ID exists, which lets an attacker enumerate IDs. Answer exactly as if the row did not exist. Use 403 only when the caller can see the resource but not change it.
4. **The owner comes from the token, never from the request.** Never trust an `ownerId` in the body, the query string or a route like `/users/{userId}/orders`. Read it from the authenticated principal.
5. **Prove it with a test.** User A creates an order and user B asks for it. Guid IDs are not authorization; they are just harder to guess.

## Patterns

### ICurrentUser from the token

```csharp
public interface ICurrentUser
{
    string Id { get; }
    bool IsInRole(string role);
}

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    // Only resolved behind RequireAuthorization(), so a missing user is a wiring bug, not an expected failure.
    public string Id => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("ICurrentUser was used on an endpoint without authentication.");

    public bool IsInRole(string role) => accessor.HttpContext?.User.IsInRole(role) ?? false;
}
```

Register it with `builder.Services.AddHttpContextAccessor()` and `builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>()`. JWT bearer maps `sub` to `ClaimTypes.NameIdentifier` by default. If you set `MapInboundClaims = false`, read `"sub"` instead.

### Owner-scoped reads, updates and deletes

```csharp
internal sealed class GetMyOrderHandler(OrdersDbContext db, ICurrentUser user) : IHandler
{
    public async Task<Results<Ok<OrderSummary>, ProblemHttpResult>> HandleAsync(Guid id, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking()
            .Where(o => o.Id == id && o.OwnerId == user.Id)   // the owner is part of the key
            .Select(o => new OrderSummary(o.Id, o.Total))
            .FirstOrDefaultAsync(ct);

        return order is null ? Problems.NotFound() : TypedResults.Ok(order);
    }
}

internal sealed class DeleteMyOrderHandler(OrdersDbContext db, ICurrentUser user) : IHandler
{
    public async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(Guid id, CancellationToken ct)
    {
        var deleted = await db.Orders
            .Where(o => o.Id == id && o.OwnerId == user.Id)
            .ExecuteDeleteAsync(ct);

        return deleted == 0 ? Problems.NotFound() : TypedResults.NoContent();
    }
}
```

The same predicate goes on `ExecuteUpdateAsync` and on list queries. A row that is missing and a row owned by someone else take the same path, so the response can't leak the difference.

### Named query filters for owner and tenant scoping (EF Core 10)

When every query on an entity must be scoped, put the scope in the model so a new query can't forget it. Named filters (new in EF Core 10) let one query lift a single filter and keep the rest.

```csharp
public sealed class Invoice
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; } = "";
    public bool IsDeleted { get; set; }
}

public static class InvoiceFilters
{
    public const string Owner = "owner";
    public const string SoftDelete = "soft-delete";
}

internal sealed class BillingDbContext(DbContextOptions<BillingDbContext> options, ICurrentUser user) : DbContext(options)
{
    public DbSet<Invoice> Invoices => Set<Invoice>();

    // A property on the context: EF Core re-reads it for every context instance.
    private string CurrentUserId => user.Id;

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Invoice>()
            .HasQueryFilter(InvoiceFilters.Owner, i => i.OwnerId == CurrentUserId)
            .HasQueryFilter(InvoiceFilters.SoftDelete, i => !i.IsDeleted);
}
```

```csharp
internal sealed class AllInvoicesForSupportHandler(BillingDbContext db) : IHandler
{
    // Support staff see every user's invoices but still never see deleted ones.
    public Task<List<Invoice>> HandleAsync(CancellationToken ct) =>
        db.Invoices.IgnoreQueryFilters([InvoiceFilters.Owner]).AsNoTracking().ToListAsync(ct);
}
```

Gate the bypass endpoint with its own permission. Add an architecture test that only lists the filters a query is allowed to lift. In the kit's modular slices, `ModuleDbContext` already applies the `tenant` filter to every `ITenantOwned` entity the same way (`modular-slices/references/building-blocks.md`).

### Resource-based handler for shared access

Ownership fits in a `Where`. Rules like "owner or anyone it's shared with can read, only the owner can edit" belong in an `AuthorizationHandler<TRequirement, TResource>`, which runs after the resource is loaded.

```csharp
public sealed class Document
{
    public Guid Id { get; set; }
    public string OwnerId { get; set; } = "";
    public string Title { get; set; } = "";
    public List<string> SharedWith { get; } = [];
}

public static class DocumentOperations
{
    public static readonly OperationAuthorizationRequirement Read = new() { Name = nameof(Read) };
    public static readonly OperationAuthorizationRequirement Edit = new() { Name = nameof(Edit) };
}

internal sealed class DocumentAuthorizationHandler
    : AuthorizationHandler<OperationAuthorizationRequirement, Document>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement, Document resource)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var allowed = userId is not null && requirement.Name switch
        {
            nameof(DocumentOperations.Read) => resource.OwnerId == userId || resource.SharedWith.Contains(userId),
            nameof(DocumentOperations.Edit) => resource.OwnerId == userId,
            _ => false,
        };

        if (allowed)
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
```

```csharp
internal sealed class RenameDocumentHandler(DocsDbContext db, IAuthorizationService authorization) : IHandler
{
    public async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(
        Guid id, string title, ClaimsPrincipal principal, CancellationToken ct)
    {
        var document = await db.Documents.FindAsync([id], ct);
        if (document is null || !(await authorization.AuthorizeAsync(principal, document, DocumentOperations.Read)).Succeeded)
            return Problems.NotFound();              // can't see it: it doesn't exist for them

        if (!(await authorization.AuthorizeAsync(principal, document, DocumentOperations.Edit)).Succeeded)
            return Problems.Forbidden();             // can see it, can't change it

        document.Title = title;
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}

internal sealed class DocsDbContext(DbContextOptions<DocsDbContext> options) : DbContext(options)
{
    public DbSet<Document> Documents => Set<Document>();
}
```

Register the handler with `builder.Services.AddSingleton<IAuthorizationHandler, DocumentAuthorizationHandler>()`. The endpoint binds `ClaimsPrincipal` directly. Minimal APIs inject the current user for that parameter.

### The cross-user test

Extend the test auth handler so a header picks the user (`X-Test-User`), then prove both reads and writes are refused. See `modular-slices/references/testing.md` for the fixture.

<!-- compile: skip -->
```csharp
public sealed class OrderOwnershipTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetOrder_OrderBelongsToAnotherUser_ReturnsNotFound()
    {
        using var alice = fixture.ClientAs("alice");
        using var bob = fixture.ClientAs("bob");
        var order = await OrdersApi.PlaceAsync(alice, fixture.ProductId, Ct);

        using var response = await bob.GetAsync($"/api/v1/orders/{order.Id}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task DeleteOrder_OrderBelongsToAnotherUser_ReturnsNotFoundAndKeepsOrder()
    {
        using var alice = fixture.ClientAs("alice");
        using var bob = fixture.ClientAs("bob");
        var order = await OrdersApi.PlaceAsync(alice, fixture.ProductId, Ct);

        using var response = await bob.DeleteAsync($"/api/v1/orders/{order.Id}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var stillThere = await alice.GetAsync($"/api/v1/orders/{order.Id}", Ct);
        Assert.Equal(HttpStatusCode.OK, stillThere.StatusCode);
    }
}
```

## Anti-patterns

### Loading by ID with no owner check

```csharp
// BAD — any signed-in user reads any order by changing the ID in the URL
var order = await db.Orders.FindAsync([id], ct);
return order is null ? Problems.NotFound() : TypedResults.Ok(order);

// GOOD — the owner is part of the lookup
var mine = await db.Orders.Where(o => o.Id == id && o.OwnerId == user.Id).FirstOrDefaultAsync(ct);
```

### Checking after the load and answering 403

<!-- compile: skip -->
```csharp
// BAD — 403 tells the caller the order exists; IDs become enumerable
var order = await db.Orders.FindAsync([id], ct);
if (order is not null && order.OwnerId != user.Id) return Problems.Forbidden();

// GOOD — someone else's order looks exactly like a missing one
if (order is null || order.OwnerId != user.Id) return Problems.NotFound();
```

### Trusting the owner from the request

```csharp
// BAD — the caller picks whose orders to read
endpoints.MapGet("/users/{userId}/orders", (string userId, OrdersDbContext db) =>
    db.Orders.Where(o => o.OwnerId == userId).ToListAsync());

// GOOD — the owner comes from the token
endpoints.MapGet("/me/orders", (ICurrentUser user, OrdersDbContext db, CancellationToken ct) =>
    db.Orders.Where(o => o.OwnerId == user.Id).ToListAsync(ct)).RequireAuthorization();
```

### A filter that captures a value instead of reading the context

<!-- compile: skip -->
```csharp
// BAD — the model is built once and cached; the first user's ID is baked in for everyone
var ownerId = user.Id;
modelBuilder.Entity<Invoice>().HasQueryFilter(InvoiceFilters.Owner, i => i.OwnerId == ownerId);

// GOOD — a property on the DbContext is evaluated per context instance
modelBuilder.Entity<Invoice>().HasQueryFilter(InvoiceFilters.Owner, i => i.OwnerId == CurrentUserId);
```

### Lifting every filter for an admin query

<!-- compile: skip -->
```csharp
// BAD — also brings back soft-deleted rows and, in a tenant app, other tenants' rows
db.Invoices.IgnoreQueryFilters();

// GOOD — lift only the filter this query is allowed to skip
db.Invoices.IgnoreQueryFilters([InvoiceFilters.Owner]);
```

## Decision Guide

| Scenario | Recommendation |
|----------|---------------|
| Single-owner resource (my orders, my invoices) | Owner predicate in every by-id query, or a named `owner` query filter |
| Every query on an entity must be scoped | EF Core 10 named query filter reading a property on the DbContext |
| Multi-tenant SaaS | Named `tenant` filter on every tenant-owned entity, plus owner checks inside the tenant |
| Shared or delegated access (share with a user, team members) | `AuthorizationHandler<OperationAuthorizationRequirement, TResource>` after loading |
| Caller can't see the resource at all | 404 with the same body as a missing row |
| Caller can see it but not change it | 403 |
| Support or admin needs to see all users' data | `IgnoreQueryFilters([owner])` behind its own permission, never a bare `IgnoreQueryFilters()` |
| Updates and deletes | `ExecuteUpdateAsync` / `ExecuteDeleteAsync` with the owner predicate; 0 rows means 404 |
| Proving it | Integration test: user A creates, user B reads, updates and deletes it and gets 404 each time |
| Who the caller is, login, roles | Use the `authentication` skill |
