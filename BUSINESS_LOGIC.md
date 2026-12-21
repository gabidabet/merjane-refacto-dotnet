# Business logic

This file explains **what the application does** and the rules behind it. The functional specification is [`docs/cahier-des-charges.md`](docs/cahier-des-charges.md) and is the source of truth; the code and the tests in `Refacto.Dotnet.Controllers.Tests` follow it, and everything below is pinned by those tests. Section 6 lists what the spec leaves open and the defects that remain.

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
2. For **each product**, apply the rule for its type (section 4). Each rule either marks the product as sellable or sends a notification.
3. **At the end of the order**, decrement `Available` by 1 and save every product marked sellable (spec: stock is decremented at the end of each order).
4. Return the order id.

Products are handled independently. One product failing to sell never blocks the others. Orders and quantities don't exist: every product in an order is one unit.

"Today" is the server's local **date** (`DateTime.Today`). Every rule compares days, never times of day.

## 4. Rules per product type

### NORMAL: an ordinary product

| Situation | Result |
|---|---|
| `Available > 0` | Sell (stock decreases at the end of the order). |
| Out of stock and `LeadTime > 0` | Send a **delay** notification. The stock is unchanged. |
| Out of stock and `LeadTime == 0` | Nothing happens. |

### SEASONAL: sold only during a season

A product is sold when **today is within the season (the first and last day included) and stock is above 0**.

Otherwise the product goes to the seasonal handler, which checks these in order:

| Order | Condition | Result |
|---|---|---|
| 1 | `today + LeadTime days` is after the season end | **Out of stock** notification: the product is *considered unavailable*. The stock is **not** changed. |
| 2 | The season has not started yet | **Out of stock** notification. Stock is kept. |
| 3 | Anything else (in season but sold out) | **Delay** notification. |

### EXPIRABLE: sold only before it expires

A product is sold when **stock is above 0 and it has not expired**. The expiry day itself is still valid; a product is expired once its expiry date has passed.

Otherwise the product goes to the expiry handler:

| Condition | Result |
|---|---|
| The expiry date has passed | **Expiration** notification with the expiry date. The product is *considered unavailable*; the stock is **not** changed. |
| Not expired, out of stock, `LeadTime > 0` | **Delay** notification (same as a NORMAL product). |
| Not expired, out of stock, `LeadTime == 0` | Nothing happens. |

### Any other type

The product is ignored: no change and no notification.

## 5. Side effects

- Stock changes are saved to the database, once per product sold, after every product of the order has been handled.
- Stock is only ever decreased by a sale. Marking a product unavailable (out of season, expired) sends a notification and never rewrites `Available`.
- Notifications go through `INotificationService`. The real implementation does nothing yet, so tests check them with a mock.
- The delay notification also writes `LeadTime` back to the product. The value is unchanged, so this write has no visible effect.

## 6. Open points and remaining defects

Covered by tests where noted. Items 1 to 4 are defects against the spec's intent that are still to fix; items 5 to 8 are cases the spec does not define, so the current choice is a product decision.

| # | Point | Where it shows |
|---|---|---|
| 1 | An **unknown order id returns 500** (null reference), not 404. | `ProcessOrderUseCase`; test `ProcessOrder_WhenOrderDoesNotExist_CurrentlyFailsWithServerError` |
| 2 | **No idempotency**: processing the same order twice sells every product twice. | `OrderProcessingUserScenarioTests` |
| 3 | Time comes from `DateTime.Today` directly, so the day boundaries can't be tested without relative dates until a clock abstraction exists. | `ProcessOrderUseCase`, `ProductService` |
| 4 | Stock is saved once per product (several `SaveChanges`), not in one transaction, so a crash mid-save leaves a partly updated order. Two concurrent orders can also oversell the same last unit. | `ProcessOrderUseCase`, `EfProductRepository` |
| 5 | A NORMAL product out of stock with `LeadTime == 0` sends nothing (the spec says "a delay is announced", without covering a delay of 0). The same holds for a non-expired EXPIRABLE product. | `ProcessOrderUseCase`, `ProductService.HandleExpiredProduct` |
| 6 | A SEASONAL product in season but sold out with `LeadTime == 0` gets a delay notification of "0 days". | `ProductService.HandleSeasonalProduct` |
| 7 | A SEASONAL product that has not started yet gets an out-of-stock notification (the spec does not describe this case). | `ProductService.HandleSeasonalProduct` |
| 8 | An unrecognised stored product type silently becomes `Unknown` and is ignored. | `ProductTypeConverter` |

Resolved by applying the spec (one commit each, see [`business-release.md`](business-release.md), BR-01 to BR-05): the first and last day of a season and the expiry day are now sellable; stock is no longer zeroed when a product becomes unavailable; an out-of-stock product that has not expired no longer gets an expiration notification; stock is decremented at the end of the order; seasonal and expirable rules compare days only; an EXPIRABLE product with no expiry date no longer crashes.

## 7. Decision cheat sheet

```
for each product in order:
  NORMAL     stock > 0 ?  sell
                       :  leadTime > 0 ? notify DELAY : (nothing)
  SEASONAL   start <= today <= end and stock > 0 ?  sell
                       :  today + leadTime > end ?  notify OUT-OF-STOCK
                       :  today < start ?            notify OUT-OF-STOCK
                       :                             notify DELAY
  EXPIRABLE  stock > 0 and expiry >= today ?  sell
                       :  expiry < today ?     notify EXPIRATION
                       :  leadTime > 0 ?       notify DELAY
  other      ignore
after the loop: decrement and save every product that was sold
```

## 8. Where each rule lives today and where it should go

Today the rules are split across `ProcessOrderUseCase` (the "can I sell it?" check) and `ProductService` (the notification cases). The target design in [`agent.md`](agent.md) puts each type's rule in one policy object (`NormalProductPolicy`, `SeasonalProductPolicy`, `ExpirableProductPolicy`) behind a use case, with the clock and notifications as ports. This document's tables are the acceptance criteria for that refactor: every row should keep a passing test.
