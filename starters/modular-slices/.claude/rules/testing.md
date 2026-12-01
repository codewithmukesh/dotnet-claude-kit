---
alwaysApply: true
description: >
  Testing defaults for .NET: xUnit v3, integration tests first with
  WebApplicationFactory and Testcontainers, no in-memory database, no mocking
  of code you own, MethodName_Scenario_ExpectedResult naming.
---

# Testing Rules

- **Integration tests first:** `WebApplicationFactory` + Testcontainers against the real database engine. They catch serialization, middleware, DI and query bugs that unit tests miss.
- **Never use `UseInMemoryDatabase` or SQLite-in-memory to stand in for the real provider.** No constraints, transactions or real SQL translation.
- **Never mock code you own.** Use the real implementation or a small fake; mocks couple tests to internals. Mock only third-party boundaries.
- **Share expensive fixtures** (containers, factories) with `IClassFixture<T>` / `ICollectionFixture<T>`; never start a container per test.
- **Assert observable behaviour** (HTTP response, database state, published event), never which internal methods were called.
- **Name tests `MethodName_Scenario_ExpectedResult`; Arrange / Act / Assert separated by blank lines; one behaviour per test.**
- **Never disable, skip or weaken a failing test to get green.** Fix the code or ask.

```csharp
// DO (xUnit v3: IAsyncLifetime uses ValueTask)
public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17").Build();
    public string ConnectionString => container.GetConnectionString();
    public async ValueTask InitializeAsync() => await container.StartAsync();
    public ValueTask DisposeAsync() => container.DisposeAsync();
}

// DON'T
options.UseInMemoryDatabase("TestDb");
[Fact(Skip = "flaky")]
```
