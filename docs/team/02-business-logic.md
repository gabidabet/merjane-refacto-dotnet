# 02 - Business logic

A team-level summary. The detailed, test-pinned rules are in [`BUSINESS_LOGIC.md`](../../BUSINESS_LOGIC.md); the functional spec (French, source of truth) is [`docs/cahier-des-charges.md`](../cahier-des-charges.md). If they disagree, the spec wins and the discrepancy gets a `BR-xx` entry.

## 1. What the business needs

A shop fulfils orders. When an order is processed, each product is sold (one unit leaves stock). When a product cannot be sold, **the customer must be told why**, and the reason depends on the product type. That customer message is the product; the stock bookkeeping is a means.

One endpoint: `POST /orders/{orderId}/processOrder` returns `200 { "id": <orderId> }`. The route and response shape are a public contract and must not change without a decision from the EM.

## 2. Vocabulary

| Term | Meaning |
|---|---|
| Product types | `NORMAL`, `SEASONAL`, `EXPIRABLE`. Anything else is `Unknown` and ignored. |
| Available | Units in stock. |
| Lead time | Days to get the product back in stock. |
| Sellable | The product passes its type's rule today, so one unit is sold. |
| "Considered unavailable" | The customer is notified. **Stock is never rewritten** (BR-04). |
| Today | The server's local date. Rules compare days, never times of day. |

Three customer notifications: **delay** (back in `leadTime` days), **out of stock**, **expiration** (expired on `date`).

## 3. How an order is processed

1. Load the order with its products.
2. For each product, apply its type's rule: it is either sellable or triggers a notification.
3. After every product has been judged, decrement stock by one and save for each sellable product (BR-05).
4. Return the order id.

Products are independent: one failing never blocks another. There are no quantities; each product in an order is one unit.

## 4. The rules at a glance

```
NORMAL     stock > 0                          -> sell
           else leadTime > 0                  -> DELAY notification
           else                               -> nothing
SEASONAL   start <= today <= end, stock > 0   -> sell        (both ends included)
           else today + leadTime > end        -> OUT-OF-STOCK
           else today < start                 -> OUT-OF-STOCK
           else                               -> DELAY
EXPIRABLE  stock > 0 and expiry >= today      -> sell        (expiry day still valid)
           else expiry < today                -> EXPIRATION
           else leadTime > 0                  -> DELAY
           else                               -> nothing
other      ignored
```

Every line is pinned by a test. Changing a rule means changing the test first, and updating `BUSINESS_LOGIC.md`.

## 5. How business rules change here

We treat any gap between the spec and the app as a tracked business defect, not a quiet fix.

1. Log it in [`business-release.md`](../../business-release.md) with the next id (`BR-06`...): spec quote, what was observed, the new rule.
2. Write the test that states the rule; watch it fail.
3. Fix it in **its own commit**, title starting with the id. Find it later with `git log --grep "BR-06"`.
4. Update `BUSINESS_LOGIC.md` if a rule table changed.

Anything the spec leaves open (section 6, items 5-8) is a **product decision**, not an engineering one. Ask the EM, who confirms with the business owner. Never settle it by picking whichever is easier to code.

## 6. Known gaps (pick your first task here)

| # | Gap | Type | Suggested first task |
|---|---|---|---|
| 1 | Unknown order id returns **500**, should be **404** | Defect | Yes. Well scoped, test-first, changes a public behaviour so call it out in the PR. |
| 2 | Processing the same order twice sells everything twice (no idempotency) | Defect | No. Needs a product decision first. |
| 3 | `DateTime.Today` is read directly; no `IClock` | Tech debt | Yes. Makes day-boundary tests deterministic. |
| 4 | One save per product, no transaction; concurrent orders can oversell | Defect | No. Needs a relational test provider (see `docs/ef-core.md`). |
| 5 | Out of stock with `LeadTime == 0` sends nothing (NORMAL, EXPIRABLE) | Spec gap | Product decision |
| 6 | Seasonal in season but sold out with `LeadTime == 0` sends "0 days" delay | Spec gap | Product decision |
| 7 | Seasonal not yet started sends out-of-stock | Spec gap | Product decision |
| 8 | Unknown stored type silently becomes `Unknown` | Spec gap | Product decision |

Also open: `NotificationService` is a no-op stub (the delivery channel is not built), and the data store is InMemory, so there is no real persistence yet.

## 7. Who owns what

| Area | Owner |
|---|---|
| Spec and rule decisions | Engineering manager, with the business owner |
| Rule implementation and tests | Whoever holds the ticket, reviewed per [04](04-code-review-guidelines.md) |
| `BUSINESS_LOGIC.md` and `business-release.md` accuracy | The author of the change that touched a rule |
