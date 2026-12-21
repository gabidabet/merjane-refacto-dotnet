# Business logic

This file explains **what the application does** and the rules behind it, as the code behaves today. It is a description of current behaviour, including quirks. It is not a specification of what the behaviour should be. The tests in `Refacto.Dotnet.Controllers.Tests` pin everything below.

For how to work on the code (TDD, hexagonal architecture, clarity), see [`agent.md`](agent.md).

## 1. Purpose

The system is the order-fulfilment step of a shop. When an order is processed, each product in it is **sold** (one unit is taken from stock). If a product can't be sold, the customer must be told why, and the reason depends on the product type.

There is one use case, exposed as one endpoint:

```
POST /orders/{orderId}/processOrder   ->  200 { "id": <orderId> }
```

## 2. Domain model

| Concept | Where | Notes |
|---|---|---|
| `Order` | `Refacto.Dotnet.Data.Entities/Order.cs` | `Id` and a list of `Items` (products). |
| `Product` | `Refacto.Dotnet.Data.Entities/Product.cs` | See the fields below. |
| `INotificationService` | `Refacto.Dotnet.Services.Contracts/INotificationService.cs` | Outbound port used to tell the customer something. The implementation is a no-op stub. |

`Product` fields:

| Field | Meaning |
|---|---|
| `Type` | `NORMAL`, `SEASONAL` or `EXPIRABLE`. The `ProductType` enum, stored as that text. Any other stored text reads as `Unknown` and is ignored. |
| `Available` | Units in stock. |
| `LeadTime` | Days needed to get the product back in stock. |
| `ExpiryDate` | Used by `EXPIRABLE` only. |
| `SeasonStartDate`, `SeasonEndDate` | Used by `SEASONAL` only. |
| `Name` | Used in notifications. |

The three notifications:

| Notification | Message to the customer |
|---|---|
| Delay | The product will be back in stock in `leadTime` days. |
| Out of stock | The product is not available. |
| Expiration | The product expired on `expiryDate`. |

## 3. What "process an order" does

1. Load the order with its products. (If it doesn't exist, the call currently crashes with a 500; see section 6.)
2. For **each product**, apply the rule for its type (section 4). Each rule either sells one unit or sends a notification.
3. Return the order id.

Products are handled independently. One product failing to sell never blocks the others. Orders and quantities don't exist: every product in an order is one unit.

"Today" always means the server's local clock (`DateTime.Now`).

## 4. Rules per product type

### NORMAL: an ordinary product

| Situation | Result |
|---|---|
| `Available > 0` | Sell: `Available` decreases by 1. |
| Out of stock and `LeadTime > 0` | Send a **delay** notification. The stock is unchanged. |
| Out of stock and `LeadTime == 0` | Nothing happens. |

### SEASONAL: sold only during a season

A product is sold when **today is strictly after the season start, strictly before the season end, and stock is above 0**. Then `Available` decreases by 1. The dates are compared by day. The season's first and last day are therefore **not** sellable.

Otherwise the product goes to the seasonal handler, which checks these in order:

| Order | Condition | Result |
|---|---|---|
| 1 | `now + LeadTime days` is after the season end | **Out of stock** notification. `Available` is set to 0. The restock would arrive too late, so the product is written off for the season. |
| 2 | The season has not started yet | **Out of stock** notification. Stock is kept. |
| 3 | Anything else (in season but sold out) | **Delay** notification. |

### EXPIRABLE: sold only before it expires

A product is sold when **stock is above 0 and the expiry date is strictly after today**. Then `Available` decreases by 1.

Otherwise the product goes to the expiry handler, which sends an **expiration** notification with the expiry date and sets `Available` to 0.

### Any other type

The product is ignored: no change and no notification.

## 5. Side effects

- Stock changes are saved to the database, once per product sold.
- Notifications go through `INotificationService`. The real implementation does nothing yet, so tests check them with a mock.
- The delay notification also writes `LeadTime` back to the product. The value is unchanged, so this write has no visible effect.

## 6. Known quirks and defects (current behaviour, not endorsed)

These are covered by tests so that a refactor can't change them by accident. Whether to fix any of them is a product decision.

| # | Quirk | Where it shows |
|---|---|---|
| 1 | An **unknown order id returns 500** (null reference), not 404. | `ProcessOrderUseCase`; test `ProcessOrder_WhenOrderDoesNotExist_CurrentlyFailsWithServerError` |
| 2 | **No idempotency**: processing the same order twice sells every product twice. | `OrderProcessingUserScenarioTests` |
| 3 | An out-of-stock **expirable product that has not expired** still gets an *expiration* notification, which is misleading. It should probably be an out-of-stock or delay message. | `ProductService.HandleExpiredProduct` |
| 4 | The "sell" branch inside `HandleExpiredProduct` can't be reached through the API. `ProcessOrderUseCase` has already made the same check, so only a direct service call reaches it. | `ProductService` |
| 5 | An expirable product with **no expiry date** and no stock crashes (`ExpiryDate` is cast without a null check). | `ProductService.HandleExpiredProduct` |
| 6 | The seasonal and expirable rules **mix two time precisions**. `ProcessOrderUseCase` compares dates (`Now.Date`) and the handlers compare date and time (`Now`). Around midnight and on boundary days the two can disagree. | `ProcessOrderUseCase`, `ProductService` |
| 7 | A seasonal product **on its first or last day** is never sold, even with stock. It gets a delay notification, or an out-of-stock notification near the end. | `ProcessOrderUseCase` |
| 8 | A NORMAL product's `LeadTime` isn't reduced or changed. The delay message just repeats it. | `ProductService.NotifyDelay` |
| 9 | ~~Product types are magic strings.~~ Now an enum, but an unrecognised stored value still silently becomes `Unknown` and is ignored. | `ProductTypeConverter` |
| 10 | Time comes from `DateTime.Now` directly, so boundary behaviour (quirks 6 and 7) can't be tested until a clock abstraction exists. | everywhere |

## 7. Decision cheat sheet

```
for each product in order:
  NORMAL     stock > 0 ?  sell
                       :  leadTime > 0 ? notify DELAY : (nothing)
  SEASONAL   start < today < end and stock > 0 ?  sell
                       :  now + leadTime > end ?   notify OUT-OF-STOCK, stock = 0
                       :  now < start ?             notify OUT-OF-STOCK
                       :                            notify DELAY
  EXPIRABLE  stock > 0 and expiry > today ?  sell
                       :  notify EXPIRATION, stock = 0
  other      ignore
```

## 8. Where each rule lives today and where it should go

Today the rules are split across `ProcessOrderUseCase` (the "can I sell it?" check) and `ProductService` (the notification cases). The target design in [`agent.md`](agent.md) puts each type's rule in one policy object (`NormalProductPolicy`, `SeasonalProductPolicy`, `ExpirableProductPolicy`) behind a use case, with the clock and notifications as ports. This document's tables are the acceptance criteria for that refactor: every row should keep a passing test.
