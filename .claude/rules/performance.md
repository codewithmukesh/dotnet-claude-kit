---
alwaysApply: true
description: >
  Performance defaults for .NET: CancellationToken propagation, TimeProvider,
  IHttpClientFactory, HybridCache, no-tracking reads and compiled hot queries.
---

# Performance Rules

- **Pass `CancellationToken` through every async call.** A dropped token keeps cancelled requests burning the database and thread pool.
- **Inject `TimeProvider`; never call `DateTime.Now` / `DateTime.UtcNow` directly.** Time becomes testable and consistent.
- **Never `new HttpClient()` per call.** Use `IHttpClientFactory` or typed clients; direct instances exhaust sockets and ignore DNS changes.
- **`HybridCache` over `IMemoryCache` / `IDistributedCache`.** Stampede protection, L1 + L2 and tag invalidation come built in.
- **Read-only queries project with `Select` or use `AsNoTracking()`; set-based changes use `ExecuteUpdateAsync` / `ExecuteDeleteAsync`.** Tracking and load-then-save cost memory and round trips.
- **Never query inside a loop (N+1).** Load what you need in one query.
- **Measure before optimizing hot paths** (BenchmarkDotNet, `dotnet-counters`); then reach for compiled queries, `ValueTask` or pooled buffers.

```csharp
// DO
public Task<OrderSummary?> GetAsync(Guid id, CancellationToken ct) =>
    db.Orders.Where(o => o.Id == id)
        .Select(o => new OrderSummary(o.Id, o.Total))
        .FirstOrDefaultAsync(ct);

// DON'T
var order = await db.Orders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id); // no token, tracked
order.CreatedAt = DateTime.UtcNow;
```
