# Business release log

Each entry is one difference between the application and the specification ([`docs/cahier-des-charges.md`](docs/cahier-des-charges.md)),
fixed in its own commit. Every fix follows TDD: the test that states the business rule was written first and seen failing,
then the code was changed to make it pass.

Commit titles start with the entry id (`BR-01`, `BR-02`, ...). Find the code change with `git log --grep "BR-01"`.

| Id | Product type | Difference spotted | Status |
|---|---|---|---|
| BR-01 | EXPIRABLE | Not sold on its expiry day | Fixed |
| BR-02 | SEASONAL | First and last day of the season not sellable | Fixed |
| BR-03 | EXPIRABLE | "Expired" message sent for a product that has not expired | Fixed |
| BR-04 | SEASONAL, EXPIRABLE | Stock erased when a product is "considered unavailable" | Fixed |
| BR-05 | ALL | Stock decremented during the order, not at its end | Fixed |

## Entries

### BR-01 - An expirable product is still sellable on its expiry day

- **Spec:** "They can be sold normally as long as they have not expired, but are no longer available once the expiry date has passed." (French original: "Ils peuvent être vendus normalement tant qu'ils n'ont pas expiré, mais ne sont plus disponibles une fois la date d'expiration passée.")
- **Spotted:** the order was only sold when `ExpiryDate > today`, so a product expiring today was already refused although its date had not passed yet.
- **Business rule now:** an expirable product with stock is sold up to and including its expiry date.
- **Test (written first, failed with stock 2 instead of 1):** `ProcessOrderUseCaseTests.Execute_ExpirableProductExpiringToday_StillSells`.
- **Change:** `ProcessOrderUseCase.ProcessExpirable` compares `ExpiryDate.Date >= today`.

### BR-02 - The first and last day of a season belong to the season

- **Spec:** "SEASONAL products are only available during certain periods of the year." and "if this delay exceeds the availability season, the product is considered unavailable."
- **Spotted:** a product was sold only strictly between the start and the end date, so on the first and the last day of the season it was refused even with stock. The unavailable check also compared a date with the current date and time, so on the last day a restock arriving today was already called "beyond the season".
- **Business rule now:** a seasonal product with stock is sold from the start date to the end date, both included. A restock that lands on the last day still fits the season. All seasonal comparisons are by day.
- **Tests (written first, failed):** `ProcessOrderUseCaseTests.Execute_SeasonalProductOnFirstOrLastDayOfSeason_Sells` (2 cases) and `ProductServiceTests.HandleSeasonalProduct_OnLastDayOfSeasonWithNoLeadTime_NotifiesDelayNotUnavailable`.
- **Change:** `ProcessOrderUseCase.ProcessSeasonal` uses `>=` and `<=` on dates; `ProductService.HandleSeasonalProduct` compares dates instead of date and time.

### BR-03 - A product that has not expired is never reported as expired

- **Spec:** "They can be sold normally as long as they have not expired" (so out of stock before expiry is an ordinary out-of-stock) and "are no longer available once the expiry date has passed" (only a passed date is an expiration).
- **Spotted:** an out-of-stock expirable product that had not expired still triggered the *expiration* notification, which told the customer something false. An expirable product without an expiry date and without stock also crashed the order.
- **Business rule now:** expiration is announced only when the expiry date has passed. Otherwise an out-of-stock expirable product behaves as a NORMAL one: a delay notification when `LeadTime > 0`, nothing when it is 0. No expiry date means it cannot have expired.
- **Tests (written first, failed):** `ProductServiceTests.HandleExpiredProduct_WhenOutOfStockButNotExpired_NotifiesDelayLikeANormalProduct`, `..._WhenOutOfStockNotExpiredAndNoLeadTime_DoesNothing`, `..._WhenExpiringToday_IsNotConsideredExpired`, `..._WhenOutOfStockWithoutExpiryDate_DoesNotCrash`, and the scenario `ExpirableProductGoesOutOfStock_CustomerIsToldTheDelayNotThatItExpiredOnTheFollowingOrder`.
- **Change:** `ProductService.HandleExpiredProduct`. The old "sell" branch is removed: `ProcessOrderUseCase` already decides when to sell, and the test that pinned that unreachable branch was deleted with it.

### BR-04 - A product that is "considered unavailable" keeps its recorded stock

- **Spec:** "the product is considered unavailable" (seasonal) and "are no longer available" (expirable). The spec only says the customer is told; it never says the stock is deleted.
- **Spotted:** when a seasonal product could not be restocked within the season, or an expirable product had expired, `Available` was set to 0 and saved. The real quantity was lost, so a corrected date, a new season or a stock count could not bring it back.
- **Business rule now:** unavailability is announced by notification only. `Available` is only ever decreased by a sale.
- **Tests (written first, failed):** `ProductServiceTests` (`..._NotifiesOutOfStockAndKeepsStock`, `..._NotifiesExpirationAndKeepsStock`), `ProcessOrderBehaviourTests` (seasonal after season end, expirable expired) and the mixed-basket scenario.
- **Change:** `ProductService.HandleSeasonalProduct` and `HandleExpiredProduct` no longer set `Available = 0` or save.

### BR-05 - Stock is decremented at the end of the order

- **Spec:** "At the end of each order, our system decrements the available value for each ordered product."
- **Spotted:** each product was decremented and saved the moment it was handled, in the middle of the order, so the stock of a product already differed from the start of the order while the rest of the order was still being decided.
- **Business rule now:** every product of the order is first judged (sell, or notify) against the stock as it was when the order started; then, at the end, `Available` is decremented and saved for each product that was sold.
- **Test (written first, failed with stock 1 instead of 2):** `ProcessOrderUseCaseTests.Execute_DecrementsStockOnlyAfterEveryProductOfTheOrderWasProcessed`.
- **Change:** `ProcessOrderUseCase.Execute` collects the sellable products in the loop (`TryProcess`) and sells them after it.

