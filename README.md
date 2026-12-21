### .NET instructions
* Ignore the DB migrations
* Do not modify the classes that carry the comment: `// WARN: Should not be changed during the exercise`
* To run the tests: `dotnet test`
* Smoke tests only: `dotnet test --filter Category=Smoke`; perf guards only: `dotnet test --filter Category=Perf` (p95 budget 250 ms, override with `E2E_P95_BUDGET_MS`)
