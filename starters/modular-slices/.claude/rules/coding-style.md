---
alwaysApply: true
description: >
  C# 14 style defaults: file-scoped namespaces, primary constructors, records,
  sealed and internal by default, collection expressions, pattern matching.
---

# C# Coding Style

- **File-scoped namespaces, one type per file, file name = type name.** Less nesting, and a type is always where its name says.
- **Primary constructors for DI; no `_field = field` assignments.** The parameter is the field.
- **Records for DTOs, requests, responses and value objects.** Immutability and value equality for free.
- **`sealed` unless designed for inheritance; `internal` unless something outside the project needs it.** Smaller API surface, and the JIT can devirtualize.
- **Collection expressions (`[1, 2, 3]`) over `new List<T> { }` / `Array.Empty<T>()`.** Shorter and the compiler picks the best construction.
- **Switch expressions and `is` patterns over if-else chains on type or value.** Exhaustiveness checks catch missed cases.
- **`Async` suffix on every method returning `Task`/`ValueTask`.** Makes a missing `await` visible at the call site.
- **`var` when the right-hand side shows the type; explicit type when it doesn't.**
- **Never block on async (`.Result`, `.Wait()`, `GetAwaiter().GetResult()`).** It starves the thread pool and deadlocks.

```csharp
// DO
internal sealed class OrderService(AppDbContext db, TimeProvider clock)
{
    public async Task<Order?> GetAsync(Guid id, CancellationToken ct) =>
        await db.Orders.FindAsync([id], ct);
}

// DON'T
public class OrderService
{
    private readonly AppDbContext _db;
    public OrderService(AppDbContext db) { _db = db; }
    public Order Get(Guid id) => _db.Orders.FindAsync(id).Result;
}
```
