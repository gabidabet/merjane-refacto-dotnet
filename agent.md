# agent.md — Guide for agents working on this repo

This is a **refactoring exercise** (.NET 7, ASP.NET Core, EF Core InMemory, xUnit + Moq).
Your job is to improve the code without changing its observable behaviour. Focus on three things, in this order:

1. **TDD**: tests first, always.
2. **Hexagonal architecture**: the domain depends on nothing.
3. **Code clarity**: intention-revealing, small, boring code.

---

## 1. Hard rules (from README)

- **Everything in the codebase is written in English**: identifiers, comments, XML docs, test names, string literals, commit messages and documentation. Never add French. The only French allowed is the original spec `docs/cahier-des-charges.md` (and short quoted excerpts of it, always accompanied by an English translation).
- Ignore DB migrations (there are none; EF InMemory is used).
- **Do NOT modify** files carrying `// WARN: Should not be changed during the exercise`:
  - `Refacto.Dotnet.Services.Contracts/INotificationService.cs`
  - `Refacto.Dotnet.Services/NotificationService.cs`
  (both were moved unchanged from the web project, see `youness-notes.md`)
  - `Tests/Controllers/SequentialCollectionDefinition.cs`
- Run tests with `dotnet test` (from the repo root).
- Integration tests must stay sequential (`[Collection("Sequential")]`).

---

## 2. What the code does today

Single endpoint: `POST /orders/{orderId}/processOrder` → returns `ProcessOrderResponse(id)`.

For each product in the order, depending on `Product.Type` (the `ProductType` enum; stored as text `NORMAL`/`SEASONAL`/`EXPIRABLE`):

| Type | Rule in `ProcessOrderUseCase` | Fallback |
|---|---|---|
| `NORMAL` | If `Available > 0` → decrement. Else if `LeadTime > 0` → `ProductService.NotifyDelay` (saves lead time, sends delay notification). | – |
| `SEASONAL` | If today is strictly inside `(SeasonStartDate, SeasonEndDate)` and `Available > 0` → decrement. | `HandleSeasonalProduct`: if `now + LeadTime > SeasonEnd` → out-of-stock notification + `Available = 0`; else if `SeasonStart > now` → out-of-stock notification; else → `NotifyDelay`. |
| `EXPIRABLE` | If `Available > 0` and `ExpiryDate > today` → decrement. | `HandleExpiredProduct`: re-checks the same condition (dead/duplicate branch, with `DateTime.Now` instead of `.Date`); otherwise expiration notification + `Available = 0`. |

Notifications go through `INotificationService` (a port; the shipped adapter `NotificationService` is a no-op).

### Layout

```
Refacto.DotNet.Controllers/
  Controllers/OrdersController.cs    thin: calls IProcessOrderUseCase
  Dtos/Product/ProcessOrderResponse  record(long id)
  Program.cs                          DI wiring, InMemory DB, `public partial class Program` for tests
Refacto.Dotnet.Services.Contracts/    IProductService, INotificationService (frozen)
Refacto.Dotnet.Services/              ProcessOrderUseCase (order loop + per-type rules), ProductService (rules + persistence call), NotificationService (no-op adapter, frozen)
Refacto.Dotnet.Data.Entities/         Order.cs, Product.cs (entities = also the domain model)
Refacto.Dotnet.Data.Contracts/        data ports: IOrderRepository, IProductRepository (no EF reference); repositories are only used by services (`OrderService`, `ProductService`), never by use cases
Refacto.Dotnet.Data.Memory/           EF adapters on the InMemory DB: AppDbContext (Order <-> Product many-to-many, no back-nav), EfOrderRepository, EfProductRepository
Refacto.Dotnet.Controllers.Tests/
  Controllers/OrdersControllerIntegrationTests.cs   WebApplicationFactory, mocked INotificationService, 6 products
```

### Known problems (the refactoring targets)

- ~~Controller does everything~~ **Done**: the order loop now lives in `ProcessOrderUseCase`; the controller is one call. The use case still does a `switch` on `ProductType` and `ProductService` still saves per product.
- The controller depends on `IProductService` (done); `AppDbContext` is now confined to `Refacto.Dotnet.Data.Memory` (done).
- `order` can be `null` → `NullReferenceException` (should be a 404). `order.Items` is nullable too.
- `Console.WriteLine(order)` debug leftover; unused `ids` variable; unused `_mockDbSet` in tests.
- Magic strings (`"NORMAL"`, `"SEASONAL"`, `"EXPIRABLE"`), `string?` Type, nullable dates used with `!`/casts (`(DateTime)p.ExpiryDate` can throw).
- Time is read from `DateTime.Now` in 5+ places, mixing `.Date` and full timestamp → untestable and inconsistent.
- `SaveChanges()` called once per product inside the loop; no transaction; `EntityState.Modified` set manually on one branch only.
- `NotifyDelay` mutates `LeadTime = leadTime` (a no-op assignment) before saving.
- Existing tests are weak: the integration test only asserts the order id; the unit test covers 1 of ~12 behaviours.
- Naming: file names must match class names; no `_ps`, `_ns`, `_ctx` or one-letter variables (done, except `ProcessOrderResponse`); `ProcessOrderResponse(long id)` has a lowercase positional property.

---

## 3. Working method

### 3.1 TDD (non-negotiable)

1. **Characterize first.** Before touching production code, write tests that pin current behaviour for every branch in the table above (including boundaries: `Available == 0`, season start/end day, `ExpiryDate == today`, `LeadTime == 0`). Run them green against the *unchanged* code.
2. **Red → Green → Refactor**, one small step at a time. Never refactor on red. Commit on green.
3. If a characterization test reveals a likely bug (e.g. the dead branch in `HandleExpiredProduct`, strict `>`/`<` on season bounds), **do not silently fix it**: keep the test documenting the current behaviour, flag it in the PR/commit message, and fix only with an explicit decision.
4. Test pyramid:
   - **Unit tests** (the bulk): domain rules with a fake clock and fake notification port. No EF, no HTTP, no Moq of `DbContext`.
   - **Integration tests**: one per endpoint outcome (200, 404), plus adapter tests (EF repository vs InMemory).
   - Keep the existing integration test green throughout.
5. Test naming: `Method_Scenario_ExpectedResult`, Given/When/Then comments only when they add clarity. Build test data with small builders (`AProduct.Normal().WithAvailable(0)...`) rather than repeating object initializers.

### 3.2 Hexagonal architecture (target)

```
            ┌────────── Domain (pure C#, no EF/ASP.NET refs) ──────────┐
 HTTP ───►  │  ProcessOrderUseCase  ──► Product rules (per type)        │
 (adapter   │         │                        │                        │
  in)       │   ports (interfaces): IOrderRepository, INotificationService, IClock
            └─────────┬───────────────────────┬────────────────────────┘
                      ▼                       ▼
            EF adapter (AppDbContext)   NotificationService (existing)
```

Guidelines:

- **Driving side**: `OrdersController` only maps HTTP ⇄ use case (parse id, call, translate result/`NotFound`). No rules, no `DbContext`.
- **Application layer**: a `ProcessOrder` use case (inject via interface) loads the order through a port, applies rules, saves **once**.
- **Domain**: model product behaviour as polymorphism or a strategy per type (`NormalProduct`, `SeasonalProduct`, `ExpirableProduct`, or `IStockPolicy` implementations) instead of an `if/else` on strings. The type strings are already an enum (`ProductType`, mapped by `ProductTypeConverter` at the EF boundary; DB text unchanged).
- **Ports** (interfaces owned by the domain/application): `IOrderRepository` (get with items, save), `IClock` (`Today`/`Now`), and the existing `INotificationService` (frozen — do not change its signature; adapt around it).
- **Adapters**: EF repository wrapping `AppDbContext`; `SystemClock`; the existing `NotificationService`. Only adapters may reference `Microsoft.EntityFrameworkCore`.
- **EF Core rules**: any data-access work (queries, saving, mapping, concurrency, EF tests) must follow [`docs/ef-core.md`](docs/ef-core.md). It is the repo's EF guide, adapted from the Microsoft docs and the `awesome-copilot` `ef-core` skill. Read it before touching `Refacto.Dotnet.Data.Memory`, `AppDbContext` or any test that uses a `DbContext`.
- Dependency direction: adapters → application → domain. Never the reverse. Wire everything in `Program.cs` (or an `AddXxx` extension).
- Pragmatic caveat: `Product`/`Order` currently double as EF entities. It's acceptable to keep them as the persistence model and introduce domain types alongside, mapping in the adapter, **or** to keep EF attributes on the entities if you document the compromise. Don't over-engineer: no extra projects/layers unless they earn their keep (folders + namespaces are enough here; separate projects are optional).
- Public contract must not change: same route, same 200 JSON shape (`{ "id": ... }`), same notifications and DB side-effects.

### 3.3 Code clarity

- Names state intent: `ProcessOrderUseCase`, `product.TryReserveOne()`, `IsInSeason(today)`; no `_ps`/`_ns`/`_ctx`, no one-letter variables or lambda parameters (`p`, `m`, `o`; only a loop index `i` and discards `_` are fine), no `MyController`/`MyUnitTests`. File names must match the class names.
- Early returns / guard clauses over nested ifs; methods ≤ ~15 lines; one level of abstraction per method.
- Remove dead code and debug output (`Console.WriteLine`, unused locals/fields, redundant branches *only once covered by tests*).
- Prefer `var`-free explicit style consistent with the repo? The repo uses explicit types and `_ =` discards; follow existing style unless refactoring the area wholesale — be consistent within a file.
- Make nullability honest: validate at the boundary, then use non-null types inside the domain; avoid `!` and casts.
- Comments explain *why* (business reason), never *what*.
- Small, focused commits ("extract IClock", "introduce ProcessOrderUseCase"), each green.

---

## 4. Suggested order of work

1. Add characterization tests (unit-level via the current `ProductService`/controller, plus a stronger integration test asserting stock levels and notifications for all 6 seed products).
2. Introduce `IClock`; inject it; make time-dependent tests deterministic.
3. **Done** (use case extracted, controller thin). Still open:  add 404 for unknown order (new behaviour — test first, call it out).
4. Introduce the repository port + EF adapter; remove `AppDbContext` from controller and domain services. **Done**: `IOrderRepository`/`IProductRepository` live in `Refacto.Dotnet.Data.Contracts`; their `Ef*` adapters are in `Refacto.Dotnet.Data.Memory`, following [`docs/ef-core.md`](docs/ef-core.md).
5. Enum **done** (`ProductType`). Still open: per-type policies; delete `ProductService` branching duplication.
6. Single `SaveChanges` per order; clean naming/files; delete dead code.
7. Final pass: `dotnet test`, review the diff for any behaviour change not backed by a test.

## 5. Definition of done

- `dotnet test` green; every business branch has a unit test.
- No `Microsoft.EntityFrameworkCore` / `Microsoft.AspNetCore` references outside adapters/composition root.
- Controller contains no business logic.
- Frozen (`WARN`) files untouched (`git diff` confirms).
- Any intentional behaviour change is listed explicitly in the commit/PR description.
