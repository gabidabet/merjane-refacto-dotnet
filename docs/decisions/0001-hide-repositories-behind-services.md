# 0001 - Use cases depend on services, never on repositories

Status: accepted

## Context
`ProcessOrderUseCase` depended on both `IOrderRepository` and `IProductService`, mixing two abstraction levels.

## Decision
Only services talk to repositories. The use case depends on `IOrderService` and `IProductService`; the stock decrement lives in `IProductService.Sell`.

## Consequences
- The use case is pure orchestration and is tested with two mocks.
- One more small service (`OrderService`) that mostly delegates.
