# Business release log

Each entry is one difference between the application and the specification ([`docs/cahier-des-charges.md`](docs/cahier-des-charges.md)),
fixed in its own commit. Every fix follows TDD: the test that states the business rule was written first and seen failing,
then the code was changed to make it pass.

Commit titles start with the entry id (`BR-01`, `BR-02`, ...). Find the code change with `git log --grep "BR-01"`.

| Id | Product type | Difference spotted | Status |
|---|---|---|---|
| BR-01 | EXPIRABLE | Not sold on its expiry day | Fixed |

## Entries

### BR-01 - An expirable product is still sellable on its expiry day

- **Spec:** "Ils peuvent être vendus normalement tant qu'ils n'ont pas expiré, mais ne sont plus disponibles une fois la date d'expiration passée."
- **Spotted:** the order was only sold when `ExpiryDate > today`, so a product expiring today was already refused although its date had not passed yet.
- **Business rule now:** an expirable product with stock is sold up to and including its expiry date.
- **Test (written first, failed with stock 2 instead of 1):** `ProcessOrderUseCaseTests.Execute_ExpirableProductExpiringToday_StillSells`.
- **Change:** `ProcessOrderUseCase.ProcessExpirable` compares `ExpiryDate.Date >= today`.

