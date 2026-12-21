# Business release log

Each entry is one difference between the application and the specification ([`docs/cahier-des-charges.md`](docs/cahier-des-charges.md)),
fixed in its own commit. Every fix follows TDD: the test that states the business rule was written first and seen failing,
then the code was changed to make it pass.

Commit titles start with the entry id (`BR-01`, `BR-02`, ...). Find the code change with `git log --grep "BR-01"`.

| Id | Product type | Difference spotted | Status |
|---|---|---|---|

## Entries

