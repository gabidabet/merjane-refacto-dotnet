# 0002 - Prefer mocks and DI over `InternalsVisibleTo`

Status: accepted

## Context
Implementations are `internal`. Exposing them to test projects couples tests to concrete classes.

## Decision
Tests resolve internal services through the public `AddServices()` composition root with the ports mocked. `InternalsVisibleTo` is allowed only where a test truly needs an internal type (today: the EF adapter tests and `Controllers.Tests` seeding).

## Consequences
- Services and E2E projects need no `InternalsVisibleTo`.
- Tests exercise the real DI wiring.
