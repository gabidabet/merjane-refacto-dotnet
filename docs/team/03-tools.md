# 03 - Tools

What we use, why, and where it is configured. If you want to add or replace a tool, write an [ADR](../decisions/README.md) first.

## Stack

| Tool | Version | Used for | Configured in |
|---|---|---|---|
| .NET / ASP.NET Core | 7.0 | Runtime and web framework | `Directory.Build.props` |
| EF Core + InMemory provider | 7.0.10 | Data access (no real DB yet) | `Refacto.Dotnet.Data.Memory` |
| Swashbuckle | 6.4.0 | Swagger UI, enabled in Development only | `Program.cs` |
| OpenTelemetry | 1.7.0 | Logs to console, plus OTLP export when `OTEL_EXPORTER_OTLP_ENDPOINT` is set | `Program.cs` |

Versions of every package are declared once, in `Directory.Packages.props` (central package management). Never put a `Version=` in a `.csproj`.

## Quality and testing

| Tool | Used for | Notes |
|---|---|---|
| xUnit 2.4 + Moq 4.20 | Unit and integration tests | Mock ports (`INotificationService`, repositories). **Never** mock `DbContext`/`DbSet`. |
| `Microsoft.AspNetCore.Mvc.Testing` | In-process API tests via `WebApplicationFactory` | `ApiIntegrationTestBase` gives each test its own DB. |
| ArchUnitNET (`TngTech.ArchUnitNET.xUnit`) | Executable architecture rules | `Refacto.Dotnet.Architecture.Tests`. See [ADR 0002](../decisions/0002-mocks-over-internals-visible-to.md) for why we do not use `InternalsVisibleTo`. |
| E2E project | Smoke and perf guards against a running API | Categories `Smoke` and `Perf`. p95 budget 250 ms locally, 500 ms in CI (`E2E_P95_BUDGET_MS`). |
| coverlet | Code coverage | Cobertura XML uploaded by CI as the `coverage` artifact. |
| `dotnet format` + `.editorconfig` | Style and analyzers | CI fails on any diff (`--verify-no-changes --severity info`). |

## Delivery

| Tool | Used for | Notes |
|---|---|---|
| GitHub + pull requests | Source control and review | Default branch `master`. |
| GitHub Actions | CI | `.github/workflows/ci.yml`: restore, format check, build, tests, perf guards, coverage upload. Runs on push to `master` and on every PR. |
| Docker | Packaging | `deploy/docker/Dockerfile`, builds from the repo root. Listens on 8080 over HTTP. |
| Helm | Kubernetes deployment | `deploy/helm/refacto-dotnet`. Keep `replicaCount` at 1 while the store is InMemory. |

## AI assistants

Claude Code (and similar agents) are welcome. The contract is [`agent.md`](../../agent.md): TDD, hexagonal architecture, clarity, English only, frozen files untouched. You own every line you commit, whoever typed it. Review AI-written diffs as strictly as a stranger's.

## Observability

- Logs use `ILogger<T>` with structured templates (`{OrderId}`), never string concatenation and never `Console.WriteLine`.
- Exported logs are filtered to **Warning and above** ([ADR 0003](../decisions/0003-log-volume-filter.md)). Errors, 4xx and requests slower than 500 ms are promoted so outliers survive the filter. Lower the level in configuration to get full detail without a rebuild.
- Exporting needs `OTEL_EXPORTER_OTLP_ENDPOINT` (Helm: `--set otel.endpoint=...`).

## Known tooling gaps

Be honest about what is not there yet; each is a candidate for a quarter's work.

| Gap | Impact |
|---|---|
| No health endpoint | Helm uses TCP probes, which cannot tell "listening" from "healthy". |
| CI does not build or push the Docker image | Releases are manual from the image build step. See [05](05-release-management.md). |
| No dependency or vulnerability scanning | Add Dependabot and `dotnet list package --vulnerable`. |
| No real database, no migrations | Everything resets on restart; concurrency bugs are invisible under InMemory. |
| .NET 7 is out of support | Plan an upgrade to the current LTS. Needs its own ADR and a green-to-green PR with no behaviour change. |
| Branch protection not documented | Confirm that `master` requires a green CI and one approval (see [04](04-code-review-guidelines.md)). |
