# Architecture decisions

One decision per file, kept short: context, decision, consequences.

| # | Decision |
|---|---|
| [0001](0001-hide-repositories-behind-services.md) | Use cases depend on services, never on repositories |
| [0002](0002-mocks-over-internals-visible-to.md) | Prefer mocks and DI over `InternalsVisibleTo` |
| [0003](0003-log-volume-filter.md) | Export Warning and above; promote slow requests to Warning |
| [0004](0004-frozen-files-moved-not-edited.md) | Frozen exercise files are moved, never edited |
| [0005](0005-grpc-for-product-service.md) | Use gRPC for the product service (proposed, example) |
