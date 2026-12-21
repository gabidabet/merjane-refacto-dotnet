# 01 - Technical onboarding

Goal: in one week you have the app running, understand its structure, and have merged a small PR.

## What this service is

An ASP.NET Core 7 API with **one use case**: process an order (`POST /orders/{orderId}/processOrder`). Each product in the order is sold, or the customer is notified why not. Data lives in EF Core **InMemory**, so nothing persists across restarts. See [02 - Business logic](02-business-logic.md).

## Day 1: set up

Prerequisites: .NET 7 SDK (CI uses `7.0.x`), Git, an IDE that honours `.editorconfig` (Rider, VS, or VS Code with C# Dev Kit). Docker and Helm are optional.

```bash
git clone <repo-url> && cd merjane-refacto-dotnet
dotnet restore Refacto.DotNet.Controllers.sln
dotnet build   Refacto.DotNet.Controllers.sln
dotnet test    Refacto.DotNet.Controllers.sln
dotnet run --project Refacto.DotNet.Controllers     # Swagger UI is on in Development
```

Useful test slices:

```bash
dotnet test --filter Category=Smoke      # end-to-end smoke tests
dotnet test --filter Category=Perf       # p95 latency guard, 250 ms (E2E_P95_BUDGET_MS overrides)
dotnet format Refacto.DotNet.Controllers.sln --verify-no-changes --severity info   # what CI checks
```

Docker: `docker build -f deploy/docker/Dockerfile -t refacto-dotnet:local .` (run from the repo root), then `docker run --rm -p 8080:8080 refacto-dotnet:local`.

**Done when:** all tests are green locally and you have called the endpoint from Swagger.

## Day 2: the architecture

Hexagonal: dependencies point inwards, the domain depends on nothing. The layout is one project per layer.

| Project | Role |
|---|---|
| `Refacto.Dotnet.Data.Entities` | `Order`, `Product`, `ProductType`. The domain model. No dependencies. |
| `Refacto.Dotnet.Data.Contracts` | Data ports: `IOrderRepository`, `IProductRepository`. |
| `Refacto.Dotnet.Data.Memory` | EF Core adapter (`AppDbContext`, `Ef*Repository`). The only place EF is allowed. |
| `Refacto.Dotnet.Services.Contracts` | Service ports: `IProcessOrderUseCase`, `IProductService`, `IOrderService`, `INotificationService`. |
| `Refacto.Dotnet.Services` | Implementations (internal): `ProcessOrderUseCase`, `ProductService`, `OrderService`, `NotificationService`. |
| `Refacto.DotNet.Controllers` | The web layer: `OrdersController`, middleware, DI wiring in `Program.cs`. |

Rules that are enforced by a test, not by goodwill (`Refacto.Dotnet.Architecture.Tests`):

- Entities depend on nothing; contracts depend only on entities.
- Services never reference the EF adapter or ASP.NET.
- Implementations are `internal`; the web layer sees only ports.
- Use cases depend on services, never on repositories ([ADR 0001](../decisions/0001-hide-repositories-behind-services.md)).

If the architecture test fails, the design is wrong, not the test. Raise it in the PR rather than loosening the rule.

Read next: [`agent.md`](../../agent.md) and the [ADRs](../decisions/README.md) (10 minutes).

## Day 3: how we write code

- **English everywhere**: identifiers, comments, tests, commit messages, docs. The only French is the original spec `docs/cahier-des-charges.md`.
- **TDD**: write the failing test first, see it fail for the right reason, then make it pass. A behaviour change without a test will not be approved.
- **Naming**: intention-revealing names, no one-letter variables (a loop `i` and `_` discards are fine), file name = class name, tests named `Method_Scenario_ExpectedResult`.
- **Comments explain why**, never what.
- **Small, boring code**: guard clauses, short methods, no dead code.
- Style is in [`.editorconfig`](../../.editorconfig). It is enforced twice: a git pre-commit hook in `.githooks/` runs `dotnet format --verify-no-changes` (installed automatically by your first `dotnet build`), and CI fails on any diff. Let the formatter fix it; do not argue about it in review.
- **Frozen files:** anything carrying `// WARN: Should not be changed during the exercise` must stay byte-for-byte unchanged ([ADR 0004](../decisions/0004-frozen-files-moved-not-edited.md)).
- Package versions live only in `Directory.Packages.props` (central package management).
- EF work follows [`docs/ef-core.md`](../ef-core.md): no `DbContext` outside the adapter, never mock `DbSet`, unique InMemory DB name per test.
- Integration tests are `[Collection("Sequential")]`. Keep them that way.

## Day 4-5: your first PR

1. Pick a "good first issue" from [02 - Business logic, section 6](02-business-logic.md#6-known-gaps-pick-your-first-task-here). The unknown-order 404 is the classic one.
2. Branch from `master`, named `<your-handle>/<short-topic>`.
3. Write the failing test, make it pass, run the full suite.
4. Open a PR using the [review checklist](04-code-review-guidelines.md). Your onboarding buddy reviews it.

## Who to ask

| Question | Ask |
|---|---|
| Anything, in week one | Your onboarding buddy (assigned by the EM) |
| Product rules unclear | The EM, who owns the spec |
| CI or deploy problem | The EM or the on-call engineer ([05](05-release-management.md)) |

## Common problems

| Symptom | Cause / fix |
|---|---|
| CI fails on `dotnet format` | Run `dotnet format Refacto.DotNet.Controllers.sln` locally and commit the result. |
| Perf test fails locally | A busy machine. Re-run, or raise `E2E_P95_BUDGET_MS` for your own run only. CI uses 500. |
| Integration tests flake | Someone removed `[Collection("Sequential")]`, or two tests share a DB name. |
| Architecture test fails | You added a forbidden reference. Move the code, do not edit the rule. |
