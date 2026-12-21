# 0005 - Use gRPC for the product service (example)

Status: proposed (illustrative, not implemented)

## Context
`IProductService` is called in-process today. If product logic became its own deployable service (for example to scale stock updates separately), callers would need a typed, low-latency contract between services.

## Decision
Expose the product service over gRPC, with the contract defined in a `.proto` file generated from the existing `IProductService` operations. The use case keeps depending on `IProductService`; a gRPC client adapter implements it, so the use case does not change.

## Consequences
- Strongly typed, versioned contract and efficient binary transport between internal services.
- Fits the existing ports-and-adapters layout: only a new adapter project is added.
- More moving parts: proto management, service discovery, and deadlines and retries on the client.
- Browser clients cannot call it directly; the REST API stays the public entry point.
