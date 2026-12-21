# EF Core guidelines for this repo

Instructions for any agent or developer touching data access. They are the official Microsoft EF Core guidance, combined with the community `ef-core` skill from `github/awesome-copilot` and **adapted to this repo's rules**: hexagonal architecture, TDD, and EF Core **7.0.x** with the InMemory provider. Where the generic skill disagrees with this repo, this file wins (see section 9).

Read [`agent.md`](../agent.md) first. This file only covers the EF-specific part.

## 1. Where EF is allowed

- `Microsoft.EntityFrameworkCore` may be referenced **only** in the adapters: the `Refacto.Dotnet.Data.Memory` project (`AppDbContext`, `Ef*Repository`), and the DI setup in `Program.cs`.
- The controller, `ProductService`, the future use case and the domain talk to `IOrderRepository` and `IProductRepository` (ports in the `Refacto.Dotnet.Data.Contracts` project). Never inject `AppDbContext` into them.
- Ports speak in domain terms (`GetWithItems`, `Save`), never `IQueryable`, `DbSet` or `EntityState`. Returning `IQueryable` from a port leaks EF into callers.
- Adding a data need = write the port method and its test first, then the adapter.

## 2. DbContext lifetime

- Register with `AddDbContext` (scoped: one instance per HTTP request). Never singleton, never static, never cached in a field that outlives the request.
- A `DbContext` is **not thread-safe**. One operation at a time; always `await` async calls before the next call on the same context.
- Repositories are scoped too, and share the request's context. That is what makes a single `SaveChanges` per use case possible.
- Don't dispose a context that DI owns.

## 3. Querying

- **Read-only data** → `AsNoTracking()`. **Data you will change and save** → keep tracking (the default). `ProcessOrder` loads and mutates, so it must track.
- Load only what you need: `Include` for the children you will use, or project with `Select` for read models. Never lazy-load; avoid N+1 (a query inside a loop).
- When including several collections, consider `AsSplitQuery()` to avoid cartesian explosion.
- Filter, sort and paginate **in the database** (`Where`/`OrderBy`/`Skip`/`Take` before `ToList`). Don't call `ToList()` and then filter in memory.
- Prefer LINQ. If you need raw SQL, use `FromSql`/`ExecuteSql` with interpolated parameters (EF parameterizes them). Never concatenate strings into SQL.
- `Single`/`First`: use `SingleOrDefault` + explicit null handling at the boundary (unknown order → `NotFound`), not a `NullReferenceException`.

## 4. Writing

- **One `SaveChanges` per unit of work.** Today `ProductService` and the controller save once per product; the target is one save per processed order, so the order is either fully applied or not at all.
- Don't set `EntityState.Modified` on an entity EF already tracks: change detection already knows. Marking it forces an `UPDATE` of **every column** and hides what changed. Only attach a *detached* entity (that is what `EfProductRepository.Save` does).
- Bulk or set-based changes (`UPDATE ... WHERE`) → `ExecuteUpdate`/`ExecuteDelete` (EF 7). They bypass change tracking and are **not supported by the InMemory provider**, so they need a relational test provider (section 7).
- **Concurrency:** decrementing `Available` is a read-modify-write. Two simultaneous orders can oversell the last unit. The fix is a concurrency token (`[Timestamp]` row version or `IsConcurrencyToken`) with a retry, or an atomic `ExecuteUpdate` guarded by `Available > 0`. This is a **behaviour change**: write the failing test first and call it out in the commit message.
- Use an explicit transaction only when one use case spans several `SaveChanges`. A single `SaveChanges` is already atomic.

## 5. Modelling and mapping

- The model today uses data annotations on the entities. When you add or change mapping, prefer fluent configuration in `IEntityTypeConfiguration<T>` classes applied from `OnModelCreating`. That keeps persistence details out of the domain types.
- Replacing the `Type` strings by an enum: keep the stored values unchanged with `HasConversion<string>()` (value conversion). The public contract and stored data must not change.
- Keep `OrderProduct` many-to-many as is (no back-navigation) unless a test needs otherwise.
- Make nullability honest: map required columns as non-nullable, and validate nullable data at the boundary once. Don't use `!` or casts such as `(DateTime)p.ExpiryDate` inside rules.

## 6. Performance and diagnostics

- Don't optimise by guessing; read the generated SQL (`ToQueryString()`, or `LogTo` in development) and measure.
- Use `EnableSensitiveDataLogging` and detailed errors in Development only.
- Replace `Console.WriteLine` with `ILogger<T>`.
- Compiled queries and `DbContext` pooling are for measured hot paths only, not for this exercise.

## 7. Testing with EF

- **Domain and use-case rules: no EF at all.** Test them against fake or mocked ports (`IOrderRepository`, `IProductRepository`, `IClock`, `INotificationService`).
- **Never mock `DbContext` or `DbSet`.** Mock the port, or use a real context. (The generic skill suggests mocking `DbSet`; we don't.)
- **Adapter tests** (`Refacto.Dotnet.Data.Memory.Tests/EfRepositoryTests.cs`): a real `AppDbContext` on InMemory with a unique database name per test (`Guid.NewGuid()`), so tests are isolated and parallel-safe.
- InMemory is **not a relational database**: it ignores transactions, constraints, and concurrency tokens, and it doesn't support `ExecuteUpdate`. When a change relies on those, switch that adapter's tests to SQLite in-memory (`Microsoft.EntityFrameworkCore.Sqlite`, `DataSource=:memory:`, keep the connection open). Add the package only when needed.
- Integration tests keep `[Collection("Sequential")]` and replace the `DbContextOptions` registration with an isolated database, as `ApiIntegrationTestBase` does.
- Assert persisted state by reloading with `AsNoTracking()` or `ChangeTracker.Clear()`, not by inspecting the in-memory instance you passed in.

## 8. Migrations

The README says to ignore them, so none exist. If they are ever introduced: one small migration per change, descriptive names, review the generated SQL, never edit an applied migration, and ship idempotent scripts or migration bundles, not `Database.Migrate()` at app start in production.

## 9. Where this repo deliberately differs from the generic skill

| Generic advice | This repo |
|---|---|
| "Mock DbContext and DbSet for pure unit tests" | Mock the **repository port** instead. |
| "Use the in-memory provider for unit tests" | Use it for adapter and integration tests only. Domain tests need no EF. |
| "Implement the specifications pattern" | Not now. Add a port method per real query; don't build a generic framework. |
| "Batch your SaveChanges" | One save per unit of work is the target (section 4). |
| "Use `DbContextFactory` for tests" | A unique InMemory database name per test is enough. |

## 10. Review checklist for any EF change

- [ ] EF types appear only in an adapter or in `Program.cs`.
- [ ] A test came first; behaviour is unchanged, or the change is declared.
- [ ] Read-only queries use `AsNoTracking`; queries that will be saved are tracked.
- [ ] No query inside a loop; no filtering after `ToList()`.
- [ ] No `EntityState.Modified` on tracked entities; one `SaveChanges` per unit of work.
- [ ] No `Console.WriteLine`; no raw SQL string concatenation.
- [ ] Frozen `WARN` files untouched.

## Sources

- Microsoft Learn: [DbContext lifetime, configuration and initialization](https://learn.microsoft.com/ef/core/dbcontext-configuration)
- Microsoft Learn: [Tracking vs. no-tracking queries](https://learn.microsoft.com/ef/core/querying/tracking)
- Microsoft Learn: [Efficient querying](https://learn.microsoft.com/ef/core/performance/efficient-querying)
- Microsoft Learn: [Efficient updating](https://learn.microsoft.com/ef/core/performance/efficient-updating) (`ExecuteUpdate`, `ExecuteDelete`)
- Microsoft Learn: [Single vs. split queries](https://learn.microsoft.com/ef/core/querying/single-split-queries)
- Microsoft Learn: [Value conversions](https://learn.microsoft.com/ef/core/modeling/value-conversions)
- Microsoft Learn: [Handling concurrency conflicts](https://learn.microsoft.com/ef/core/saving/concurrency)
- Microsoft Learn: [Testing applications that use EF Core](https://learn.microsoft.com/ef/core/testing/)
- Community skill: [`ef-core` in github/awesome-copilot](https://github.com/github/awesome-copilot/blob/main/skills/ef-core/SKILL.md)
- Article: [EF Core DbContext: configuration and best practices (Milan Jovanović)](https://milanjovanovic.tech/blog/dbcontext-configuration-best-practices)
