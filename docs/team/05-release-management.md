# 05 - Release management

How code gets from `master` to production, and how we recover when it goes wrong. Sections marked **(target)** describe the process we are moving to; the rest reflects what exists today.

## Today's reality

- Branch `master` is the trunk. CI runs on every PR and on push to `master`: restore, format check, build, tests (no perf), perf guards, coverage upload.
- A Dockerfile and a Helm chart exist in `deploy/`. **CI does not yet build, push or deploy the image.** Releases are cut by hand from a green `master` until section 7 is done.
- The data store is InMemory: every deploy and restart resets data, and only **one replica** is supported.

## 1. Principles

1. `master` is always releasable. Never merge on red.
2. Small, frequent releases beat big, rare ones.
3. Every release is traceable: a version, a tag, a change list.
4. Rolling back is a normal, rehearsed action, not an emergency invention.
5. A business-rule change is a release-worthy event and is called out explicitly.

## 2. Branching

Trunk-based with short-lived branches.

| Branch | Purpose |
|---|---|
| `master` | Trunk. Protected: PR required, green CI, approvals per [04](04-code-review-guidelines.md). |
| `<handle>/<topic>` | Feature or fix. Live for days, not weeks. Delete after merge. |
| `hotfix/<topic>` | Urgent fix, branched from the release tag. Section 6. |

Commit and PR titles: imperative mood, English. Business-rule fixes start with `BR-xx`.

## 3. Versioning

[Semantic Versioning](https://semver.org): `MAJOR.MINOR.PATCH`.

| Bump | When |
|---|---|
| MAJOR | Breaking change to the route or response shape, or a data-incompatible change |
| MINOR | New behaviour or business rule, backwards compatible |
| PATCH | Bug fix, no new behaviour |

The Helm chart's `appVersion` (currently `1.0.0` in `Chart.yaml`) is the release version; bump `version` (the chart itself) only when the chart changes. Docker images are tagged with the release version, e.g. `refacto-dotnet:1.2.0`. Never deploy `latest`.

## 4. Release process

**Cadence:** on demand, at least every two weeks if `master` has user-facing changes. No releases on Fridays after 14:00 unless it is a hotfix.

**Roles:** the *release owner* (rotates weekly, named in the team channel) runs the checklist. The EM approves releases that change a business rule or the API contract.

### Checklist

1. **Freeze check:** `master` CI is green on the commit to release; no open `blocker` PRs touching it.
2. **Review the change list:** `git log <last-tag>..master --oneline`. Note every `BR-xx`, every behaviour change, every config or Helm change.
3. **Decide the version** (section 3) and update `Chart.yaml` `appVersion` in a PR titled `Release X.Y.Z`.
4. **Run the full suite**, including perf and smoke, once locally or in CI on that commit:
   `dotnet test Refacto.DotNet.Controllers.sln`
5. **Tag:** `git tag -a vX.Y.Z -m "Release X.Y.Z" && git push origin vX.Y.Z`.
6. **Build the image** from the tag: `docker build -f deploy/docker/Dockerfile -t <registry>/refacto-dotnet:X.Y.Z .` and push it.
7. **Deploy to staging** (if available), run the smoke tests, then:
   `helm upgrade --install refacto deploy/helm/refacto-dotnet --set image.repository=<registry>/refacto-dotnet --set image.tag=X.Y.Z --set otel.endpoint=<collector>`
8. **Verify production** (section 5).
9. **Announce** in the team channel with the release notes (template below), and create the GitHub Release from the tag.

### Release notes template

```markdown
## vX.Y.Z - YYYY-MM-DD

### Business changes
- BR-xx: <rule change in plain words>

### Fixes
- ...

### Technical
- ...

### Upgrade notes
<config, Helm values, data reset, none>
```

## 5. Verification after deploy

Within 15 minutes of the rollout:

- [ ] Pod is running and not restarting (`kubectl get pods`, `kubectl rollout status`).
- [ ] `POST /orders/<known id>/processOrder` returns 200 with the expected id.
- [ ] No new Error logs; Warning rate in line with the previous release (logs are exported at Warning and above, [ADR 0003](../decisions/0003-log-volume-filter.md)).
- [ ] Latency in line with the perf budget (p95 under 250 ms).

The chart uses TCP probes only, so "pod is Ready" does not prove the API works. The manual call is not optional. Adding a health endpoint removes this gap (see section 7).

## 6. Rollback and hotfix

**Rollback first, debug second.** If the verification fails or users are affected:

```bash
helm rollback refacto            # previous revision
helm history refacto             # confirm the revision
```

Then announce it, open an incident note (section 8), and fix forward on a normal PR. Remember that with InMemory data a rollback also resets data.

**Hotfix:** only for user-impacting defects with no workable rollback.

1. Branch `hotfix/<topic>` from the affected tag.
2. Write the failing test, fix, run the suite. One approval minimum, from someone who is not the author.
3. Tag `vX.Y.(Z+1)`, build, deploy, verify as above.
4. Merge the same fix into `master` the same day. A hotfix that exists only on a branch will come back as a regression.

## 7. Roadmap (target)

In priority order:

1. **CI builds and publishes the image** on tag push (`v*`), tagged with the release version.
2. **Health endpoint** (`/healthz`) and switch Helm probes from TCP to HTTP.
3. **Automated release notes** from `BR-xx` commits and PR titles.
4. **Staging environment** with automatic smoke tests after deploy.
5. **Vulnerability scanning** (Dependabot, `dotnet list package --vulnerable`, image scan).
6. **Real database with migrations**, which also changes the rollback story: schema changes must be backwards compatible for one release (expand, then contract).
7. **Runtime upgrade** from .NET 7 to a supported LTS.

## 8. Incidents and learning

Any rollback or hotfix gets a short, blameless write-up within 3 working days:

- What happened, and what users saw
- Timeline (detected, mitigated, resolved)
- Root cause, and why tests and review did not catch it
- Actions with an owner and a date, including the test that would have caught it

Reviewed in the next team meeting. The goal is a better system, not a culprit.

## 9. Release metrics (track from the first release)

| Metric | Healthy |
|---|---|
| Release frequency | At least every two weeks |
| Change failure rate (releases needing rollback or hotfix) | Under 15% |
| Time to restore | Under 1 hour |
| Lead time (merge to production) | Under 1 day |
