# 04 - Code review guidelines

Reviews exist to protect users and spread knowledge, not to prove cleverness. Be kind to the person, strict with the code.

## Principles

1. **Review the change, not the author.** Comment on code, ask questions, avoid "you".
2. **Automate the boring part.** Style belongs to `dotnet format`, never to a reviewer. If CI is red, do not review yet.
3. **Small PRs.** Aim for under 400 changed lines, one purpose. Larger work is split, or the author walks the reviewer through it live.
4. **Behaviour change must be visible.** The PR description says what changed for users, or says "no behaviour change".
5. **Everyone reviews, everyone is reviewed**, including the EM.

## Roles and timing

| Who | Expectation |
|---|---|
| Author | Self-review the diff first. Tests green locally. Fill in the PR template below. |
| Reviewer | First response within **1 working day**. Review within **2**. If you cannot, say so and reassign. |
| Approver | One approval to merge. **Two** for changes to business rules, public API contract, architecture rules, CI, or deploy files. |
| Merge | The author merges after approval and green CI. Squash-merge keeps `master` readable; keep the `BR-xx` prefix in the title. |

## PR description template

```markdown
## What and why
<one paragraph; link the ticket or BR-xx entry>

## Behaviour change
<none | what users or the API will observe differently>

## How it was tested
<tests added; manual steps if any>

## Risk and rollback
<what could go wrong; how to revert>
```

## What to look for, in priority order

### 1. Correctness and business rules
- Does it match the spec ([02](02-business-logic.md))? Check boundaries: stock 0, first/last day of a season, expiry day, lead time 0.
- Is any rule changed without a test written first, a `BR-xx` entry and an updated `02-business-logic.md`?
- Null handling honest at the boundary; no new `!` or unchecked casts.
- Dates compared by day, not timestamp.

### 2. Tests
- Is there a test that **failed before** the fix? Ask to see it red if unsure.
- Tests assert behaviour (stock, notifications, response), not implementation details.
- Name follows `Method_Scenario_ExpectedResult`. No `Thread.Sleep`, no shared state, no real clock or network.
- Mocks only at ports. No mocked `DbContext`/`DbSet`.
- Integration tests stay `[Collection("Sequential")]`.

### 3. Architecture
- Layers respected; the architecture tests pass **unmodified**. A PR that edits an architecture rule needs two approvals and an ADR.
- No EF or ASP.NET types leaking out of adapters. Controllers contain no business logic.
- New implementation classes are `internal`, registered in the layer's `ServiceCollectionExtensions`.
- Frozen `// WARN: Should not be changed during the exercise` files are untouched (`git diff` on them is empty).

### 4. Readability
- Names reveal intent; no one-letter names; file name matches class.
- Short methods, guard clauses, no dead code, no debug output.
- Comments explain why, never what.
- English only.

### 5. Operations and security
- Structured logging with templates; no secrets or personal data in logs.
- New config documented in `deploy/README.md` and the Helm `values.yaml`.
- No new package without a reason; versions only in `Directory.Packages.props`.
- Input validated at the controller boundary.
- Performance: no query inside a loop; perf guards still green.

## Writing comments

Label every comment so the author knows what is required. Unlabelled comments are treated as **suggestions**.

| Prefix | Meaning | Blocks merge? |
|---|---|---|
| `blocker:` | Bug, broken rule, missing test, architecture violation | Yes |
| `question:` | I do not understand; please explain or add a comment in the code | Until answered |
| `suggestion:` | Better idea; author decides | No |
| `nit:` | Trivial taste | No |
| `praise:` | Something done well. Do this often | No |

Good: `blocker: on the last day of the season this returns out-of-stock, but the spec says both ends are included (BR-02). A test for 'today == SeasonEndDate' would catch it.`
Bad: `This is wrong.`

If a thread goes past two rounds, stop typing and talk (call or pairing). Write the outcome back in the PR.

## Disagreement

1. Reviewer and author talk synchronously.
2. Still stuck: a second engineer decides.
3. Still stuck, or it touches a business rule: the EM decides and records it (ADR if it is design-level).

The reviewer's job is not to rewrite the PR their way. If it is correct, tested and readable, approve it.

## Reviewing AI-assisted code

Same bar, plus: check for invented APIs, tests that assert the code instead of the rule, quietly changed behaviour, and edits to frozen files. The author must be able to explain every line.

## Reviewer checklist (copy into your head)

- [ ] CI green, PR small and described
- [ ] Behaviour change stated; spec and `BR-xx` updated if a rule moved
- [ ] Test existed first and fails without the change
- [ ] Architecture tests untouched; frozen files untouched
- [ ] Names, nulls, dates, logging fine
- [ ] I would be comfortable being on call for this
