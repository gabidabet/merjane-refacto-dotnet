# Order processing: refactoring showcase (.NET 7)

A refactoring exercise turned into a small, production-minded service. The brief was to improve a legacy ASP.NET Core codebase **without breaking the frozen files**. This README is the reviewer's map: what was done, why, and where to look.

> **Transparency:** AI assistance was allowed for this exercise and was used (Claude Code). Every change was requested, reviewed and committed step by step by me; the commit history (47 commits on `youness-devs`) is the audit trail.

## Exercise instructions (original)

* Ignore the DB migrations.
* Do not modify the classes that carry the comment `// WARN: Should not be changed during the exercise`.
* Run the tests: `dotnet test`.
* Smoke tests only: `dotnet test --filter Category=Smoke`. Perf guards only: `dotnet test --filter Category=Perf` (p95 budget 250 ms, override with `E2E_P95_BUDGET_MS`).

## 30-second summary

| Area | Outcome |
|---|---|
| Architecture | One project with everything became a **hexagonal** solution of 11 projects. Direction of dependencies is enforced by **architecture tests**, not by convention. |
| Process | **TDD** throughout. 5 business-rule defects found by reading the spec, each fixed in its own commit (`BR-01` to `BR-05`), test first, seen failing. |
| Quality | 90 tests (unit, adapter, integration, architecture, smoke, perf). `.editorconfig` + `dotnet format` enforced by a git hook and by CI. |
| Operability | OpenTelemetry logging with durations, a volume filter, slow-request detection, a global exception handler. |
| Delivery | GitHub Actions CI, multi-stage Dockerfile, Helm chart. |
| Leadership | 5 ADRs, a team handbook (onboarding, review guidelines, release management), an agent guide for AI-assisted work. |

## Architecture (hexagonal)

The domain depends on nothing. Adapters depend on ports. The web layer is just another adapter.

```mermaid
flowchart LR
    subgraph Adapters
        C[Controllers<br/>ASP.NET Core]
        M[Data.Memory<br/>EF Core InMemory]
        N[NotificationService<br/>frozen no-op]
    end
    subgraph Application
        S[Services<br/>ProcessOrderUseCase<br/>ProductService, OrderService]
    end
    subgraph Ports
        SC[Services.Contracts<br/>IProductService, IOrderService<br/>INotificationService]
        DC[Data.Contracts<br/>IOrderRepository<br/>IProductRepository]
    end
    E[Data.Entities<br/>Order, Product, ProductType]

    C --> SC
    S --> SC
    S --> DC
    M --> DC
    N --> SC
    SC --> E
    DC --> E
```

| Project | Role |
|---|---|
| `Refacto.Dotnet.Data.Entities` | Domain entities. Depends on nothing. |
| `Refacto.Dotnet.Data.Contracts` | Persistence ports (`IOrderRepository`, `IProductRepository`). |
| `Refacto.Dotnet.Services.Contracts` | Application ports (`IProductService`, `IOrderService`, `INotificationService`). |
| `Refacto.Dotnet.Services` | Use case and services. Contains the business rules. |
| `Refacto.Dotnet.Data.Memory` | EF Core InMemory adapter. |
| `Refacto.DotNet.Controllers` | HTTP adapter, middleware, composition root. |

**Rules that a test enforces** (`Refacto.Dotnet.Architecture.Tests`, 14 tests): entities reference nothing, ports reference only entities, services never reference the data adapter or the web, the web never references data or implementations, EF Core stays inside the data adapter. A violation fails the build, not a code review.

Key design moves, each with a commit:

* The controller used to hold the logic and talk to `AppDbContext`. It now calls one use case (`ProcessOrderUseCase`).
* Magic strings (`Product.Type`) became the `ProductType` enum.
* The use case used to depend on both repositories and services. Repositories are now hidden behind services ([ADR 0001](docs/decisions/0001-hide-repositories-behind-services.md)).
* The two files the exercise froze were **moved to their new projects unchanged** ([ADR 0004](docs/decisions/0004-frozen-files-moved-not-edited.md)); `.editorconfig` marks them as generated so the formatter never rewrites them.

## TDD and business correctness

The functional spec (`docs/cahier-des-charges.md`, French, the only French file allowed) was compared with the code. Five differences were found and logged in [`business-release.md`](business-release.md). Each one follows the same loop: write the test that states the rule, watch it fail, fix, commit with the id as title.

| Id | Defect | Fixed in |
|---|---|---|
| BR-01 | Expirable product refused on its expiry day | `a1bc507` |
| BR-02 | First and last day of a season not sellable | `8ad6538` |
| BR-03 | "Expired" message sent for a product that had not expired | `105dffc` |
| BR-04 | Recorded stock erased when a product became unavailable | `a363d5e` |
| BR-05 | Stock decremented mid-order instead of at its end | `99e69a4` |

`git log --grep "BR-0"` lists them. Tests follow Arrange / Act / Assert and use intention-revealing names (`Execute_ExpirableProductExpiringToday_StillSells`).

### Test pyramid

| Project | Tests | What it proves |
|---|---|---|
| `Services.Tests` | 28 | Business rules, with mocked ports. No `InternalsVisibleTo` needed ([ADR 0002](docs/decisions/0002-mocks-over-internals-visible-to.md)). |
| `Data.Memory.Tests` | 12 | The EF adapter honours the repository contracts. |
| `Controllers.Tests` | 31 | HTTP behaviour, middleware, end to end through `WebApplicationFactory`. |
| `Architecture.Tests` | 14 | Layer rules. |
| `E2E.Tests` | 5 | 3 smoke tests, 2 perf guards (200 sequential calls, 20 concurrent clients, p95 budget). Swaps only public ports. |

Two layers sit above the unit tests and are worth calling out: **integration tests** (`Controllers.Tests`) boot the real ASP.NET Core pipeline with `WebApplicationFactory` and an isolated InMemory database, and **E2E tests** (`E2E.Tests`) go through HTTP with only the public ports replaced, so they need no `InternalsVisibleTo`. Smoke and perf runs are selectable by trait (`Category=Smoke`, `Category=Perf`).

## Observability

* OpenTelemetry logging: console always, OTLP only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set.
* Request, service and repository logs carry **durations** so support can see where time goes.
* Log volume is cut at the exporter (`Warning` and above), while slow requests (500 ms or more) and 4xx are promoted to `Warning` so outliers still surface ([ADR 0003](docs/decisions/0003-log-volume-filter.md)).
* `GlobalExceptionMiddleware` logs every unhandled exception once.

## Engineering practices (tech lead hat)

* **Style is automated.** `.editorconfig` defines naming, braces, usings and explicit types. A pre-commit hook (`.githooks/`, installed by the first `dotnet build`) and the CI step both run `dotnet format --verify-no-changes --severity info`.
* **Centralised build and dependency control.** `Directory.Build.props` holds the settings every project shares (target framework, nullable, implicit usings, analyzers, git hook install). `Directory.Packages.props` turns on central package management: every package version is declared once, so a project cannot drift to its own version and an upgrade or a security fix is a one-line change.
* **Static analysis.** `SonarAnalyzer.CSharp` is referenced for every project from `Directory.Build.props` (analyzer only, never shipped), so Sonar rules show up in the IDE, in `dotnet build` and in CI. Findings found on first run were fixed (nested ternary, unused variable, `RunAsync`); the dispose-pattern rule is switched off for test fixtures in `.editorconfig`.
* **Readable code rules** in [`agent.md`](agent.md): file names match class names, no one-letter variables, English only, tests first.
* **CI** ([`.github/workflows/ci.yml`](.github/workflows/ci.yml)): restore, format check, build, tests, perf guard with a relaxed budget for shared runners, coverage artifact.
* **Deploy** ([`deploy/`](deploy/README.md)): multi-stage Dockerfile (non-root, cached restore layer) and a Helm chart.

## Engineering management (EM hat)

* **Decisions are written down**: [ADRs](docs/decisions/README.md), one decision per file. ADR 0005 (gRPC for the product service) is marked *proposed, illustrative, not implemented* on purpose.
* **A team handbook** in [`docs/team/`](docs/team/README.md): onboarding, business logic, tools, code review guidelines, release management (with a "today's reality" section and a target process).
* **Honest status** instead of a polished story; see below.

## Run it

```bash
dotnet test                                   # everything
dotnet test --filter "Category!=Perf"         # what CI runs first
dotnet run --project Refacto.DotNet.Controllers   # http://localhost:5122
curl -X POST http://localhost:5122/orders/1/processOrder
```

The InMemory database starts empty, so the demo endpoint returns 500 for an unknown order until data is seeded; the E2E tests fake the order port to avoid this.

## What I would do next, if I had time

In priority order, with the reason for each:

1. **Return 404 for an unknown order** (today it is 500). Tests pin the current behaviour, so this is a small contract change: update the test first, then the use case and the exception mapping.
2. **Make order processing idempotent.** Processing the same order twice decrements stock twice. Needs a "processed" marker on the order and a test that replays a request.
3. **Add a `/health` endpoint** (liveness and readiness) and switch the Helm probes from TCP checks to HTTP.
4. **Prove the delivery chain.** Build the Docker image, run `helm lint` and `helm template`, and watch the CI workflow run on GitHub; none of these has been executed yet. Add a Docker build and `helm lint` step to CI, and a status badge once the repository path is final.
5. **Add traces and metrics** to complete the OpenTelemetry work started with logging.
6. **Raise the static-analysis bar.** SonarAnalyzer rules are on (see `Directory.Build.props`); next, triage the findings, turn the agreed ones into errors, and connect SonarCloud for a quality gate and coverage trend.

Local verification so far: all tests and the format check were run on my machine; the items in point 4 were not.
