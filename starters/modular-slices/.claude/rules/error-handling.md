---
alwaysApply: true
description: >
  Enforces TypedResults unions for expected HTTP failures, ProblemDetails with
  stable error codes, and boundary-only exception handling in .NET projects.
---

# Error Handling Rules

- **Expected failures are return values.** HTTP handlers return a `TypedResults` union such as `Results<Created<OrderResponse>, ProblemHttpResult>`; the compiler checks every branch and OpenAPI documents each status code.
- **Never throw for not found, conflict or a broken business rule.** Return `Problems.NotFound()`, `Problems.Conflict(code, detail)` or `Problems.RuleBroken(code, detail)`. Exceptions hide control flow.
- **Use `Result<T>` only outside HTTP handlers** (shared domain services, background jobs, libraries) where callers can't consume HTTP result types.
- **Every error response is ProblemDetails (RFC 9457) with a stable `code` extension:** `<module>.<reason>` in kebab case for business errors (`orders.already-cancelled`), a general code otherwise (`not-found`, `validation-failed`). Clients switch on codes; detail text changes.
- **Every web host has `app.UseExceptionHandler()` + `AddProblemDetails()`.** Without it, unhandled exceptions leak stack traces.
- **Catch `Exception` only at the outermost boundary; never catch-and-rethrow without adding context; never leave a `catch` empty.** Broad or empty catches swallow bugs.
- **Validate at the edges (request bodies, external responses, config), not again inside internal methods.**

```csharp
// DO
internal sealed class CancelOrderHandler(OrdersDbContext db) : IHandler
{
    public async Task<Results<NoContent, ProblemHttpResult>> HandleAsync(Guid id, CancellationToken ct)
    {
        var order = await db.Orders.FindAsync([id], ct);
        if (order is null) return Problems.NotFound();
        if (order.IsCancelled) return Problems.Conflict("orders.already-cancelled", "Order is already cancelled.");
        order.Cancel();
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }
}

// DON'T
if (order is null) throw new NotFoundException($"Order {id} not found");
```
