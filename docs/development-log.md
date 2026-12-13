# Development Log

Maintained alongside the code. Newest entries at the bottom of each section.

## Progress

Chronological. "Prompt N" refers to `docs/ai/prompts.md`.

| Date | Prompt | Step | Notes |
|---|---|---|---|
| 2026-12-13 | 1 | Project setup | Created `CLAUDE.md`, `docs/ai/prompts.md`, `docs/development-log.md` from the technical task PDF. |
| 2026-12-13 | 2 | Git + workflow rules | `git init` (branch `main`), `.gitignore`, workflow and time-tracking rules in `CLAUDE.md`. |
| 2026-12-13 | 3 | Initial commit | PDF git-ignored (kept locally), measured time tracking adopted, single initial commit `c2d6ceb`. |
| 2026-12-13 | 4-5 | Implementation plan | Plan approved by the user and saved as `docs/Plan.md`: 4 src + 2 test projects, design decisions, phases 0-8, testing strategy. Environment: .NET SDK 10.0.400, Docker CLI 29.2.1, daemon not running. |
| 2026-12-13 | 6 | Requirements extraction | `docs/business-logic.md` (BL-xx), `docs/requirements.md` (FR/NFR/PR, tests, cross-check against PDF and Plan), documentation map in `CLAUDE.md`. Found IN-01..06 and GP-01..12. |
| 2026-12-13 | 7 | Approvals and amendments | User approved the history trigger, error codes, anonymous health/OpenAPI and all assumptions. Outbox changed (failed deliveries count, lease token recovery, per-corporation fairness); numeric limits documented; history ordered by version; Docker port handling, OpenAPI for manual schemas and verified migration locking added to the Plan. Log and time tracking repaired. Second commit made `7f9093f`. Implementation not started. |
| 2026-12-13 | 8-9 | Claude workflow setup | Checked the environment: Superpowers and GSD are **not installed** (only `watermarks-remover`; the official marketplace on disk has neither). Not installed without asking. Created a minimal project-local setup: skills `implement-phase`, `verify-phase`; agents `bl-verifier`, `arch-reviewer`; rules `architecture`, `testing`; scripts `check-architecture.sh`, `bl-coverage.sh`, `turn-time.sh`; `.claude/settings.json` permissions. `CLAUDE.md` got a workflow section (when to use which). Prompt 9: timestamps in `prompts.md` headings (applied, earlier entries backfilled with `~`). Implementation not started. |
| 2026-12-13 | 10 | Phase 0: scaffolding | `DamageAssessment.slnx` with 4 src + 2 test projects, `global.json` (SDK 10.0.100, latestFeature), `Directory.Build.props` (net10.0, C# 14, nullable, warnings as errors, analysis latest-recommended), `Directory.Packages.props` (central versions, only packages in use), `.editorconfig`, empty `AddApplication`/`AddInfrastructure`, minimal Api `Program.cs` (controllers only). Tests: `DependencyRulesTests` (4, reads csproj references and packages) and `ApiHostSmokeTests` (1, WebApplicationFactory). Build 0 warnings/0 errors; 5 tests pass; architecture script OK. `/verify-phase 0`: arch-reviewer PASS, bl-verifier PASS (no BL rules belong to P0; NFR-01, NFR-09, NFR-10 covered). Awaiting commit approval. |
| 2026-12-13 | 11 | Phase 0 verification | Re-ran `/verify-phase 0` read-only. Build passed with 0 warnings/0 errors; all 5 tests passed; architecture check passed; BL coverage reported no P0 rules implemented as expected. Both exact custom reviewers were unavailable due to backend model rejection, so two general-purpose read-only fallback reviewers independently returned PASS with no blockers. Repository remains uncommitted and awaiting commit approval. |
| 2026-12-13 | 12 | Phase 1: Domain + unit tests | Domain (no references, no packages): `Vocabulary` enums, `RoutingConfiguration.For` (override replaces default), `RoutingPolicy` (rules 1-5 in order, `>=` threshold, missing documents photo-first), `AssessmentRequest` aggregate (`Create`, `AddDocuments`, `Apply`; version, history, submitted vs current documents), `HistoryEntry` (+ `StatusChanged` for the outbox), `IntakeData`, `ChangeResult`. 54 new unit tests (58 total) tagged with BL ids; 25 of 74 BL rules cited by tests (the rest belong to later phases; BL-10/11/14/15/16 are seed data for Phase 2). Build 0 warnings. `/verify-phase 1`: arch-reviewer PASS, bl-verifier PASS; applied the reviewers' log SHOULD-FIX and the duplicated-`MissingDocuments` NIT. Awaiting commit approval. |

## Approved decisions

| # | Date | Decision | Alternatives considered | Why |
|---|---|---|---|---|
| 1 | 2026-12-13 | Project name is `DamageAssessment`; docs structure as above. | n/a | Requested by the user. |
| 2 | 2026-12-13 | Workflow: no commit/push without approval; step-by-step with verification; approval needed for major architectural decisions and breaking changes; 8-hour hard limit with time tracking. | n/a | Requested by the user. |
| 3 | 2026-12-13 | Assignment PDF stays local and is git-ignored; initial setup is a single commit; time is measured with `date`, not estimated. | Committing the PDF | Requested by the user. |
| 4 | 2026-12-13 | Approved `docs/Plan.md`, including: version-column ETag; manual JSON parsing with all-errors collector; migrations at startup under EF advisory lock; outbox `SKIP LOCKED` + lease, no per-request ordering guarantee (`sequence` in payload); echo image as compose webhook receiver; seed data inside a migration; names for routingReason, audit triggers, event types, error codes. | xmin ETag, FluentValidation, separate migrator container, ordered outbox, Serilog, MediatR | Simplicity and correctness under concurrency; see plan section "Key design decisions". |
| 5 | 2026-12-13 | History immutability enforced by a DB trigger; history ordered by request version. | Code-only guard; ordering by timestamp | The PDF says history is never updated or deleted; timestamps can tie or skew. |
| 6 | 2026-12-13 | Error codes (`validation_failed` for body problems, `invalid_filter` for query problems, plus `payload_too_large`); `/health` and `/openapi/v1.json` anonymous; all former [ASSUMED] rules approved (now [APPROVED]). | n/a | User approval of requirements.md findings IN-03, IN-04, GP-01..12. |
| 7 | 2026-12-13 | Outbox: only failed deliveries count as attempts; lease token + expiry for crash recovery; per-corporation claiming and concurrency caps. | Counting leases as attempts (rejected by the user) | Crash must not burn attempts; one corporation must not delay others. |
| 8 | 2026-12-13 | Amounts accept trailing zeros; numeric limits documented in `business-logic.md` section 12; 64 KiB body limit. | n/a | User request; avoids 500s on extreme values. |
| 9 | 2026-12-13 | Configurable Docker host ports (API range 8080-8089, DB 127.0.0.1:5433); OpenAPI documentation records for manually parsed bodies with a contract test; migration lock verified by a concurrent-migration test, fallback `pg_advisory_lock`. | Fixed ports; relying on the claimed lock | User request; see Plan decisions 11, 13a, 14. |
| 10 | 2026-12-13 | Claude workflow: one loop (`/implement-phase`), one verification point (`/verify-phase` with two read-only agents + scripts), built-in `/code-review` for phases 4, 5, 7 and `/simplify` for phase 8; no Superpowers/GSD (not installed); rules in `.claude/rules` by path; commit, push, `git add -f` and `docker compose down -v` always ask. | Installing Superpowers/GSD; one agent per role (implementer, tester, reviewer); hooks | Simplicity and the remaining time budget; avoids two competing workflows. |
| 11 | 2026-12-13 | `docs/ai/prompts.md` headings carry date and time (`## Prompt N: YYYY-MM-DD HH:MM:SS`). | Date only | User request (Prompt 9). |

| 12 | 2026-12-13 | Phase 0 package/tooling choices: NUnit 4.6.1 (not 5.0.0, proven line), NUnit3TestAdapter 6.4.0, Microsoft.NET.Test.Sdk 18.13.0 (VSTest runner), Mvc.Testing 10.0.16, `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.16 in Application (allowed by the Plan's "Microsoft.Extensions.*.Abstractions if needed"; row added to the Plan table); `AddInfrastructure()` takes no `IConfiguration` yet (avoids an extra package; Phase 2 adds what it needs); `.editorconfig` disables CA1707 in tests so `Method_Scenario_Expected` names work; analysis level `latest-recommended` with warnings as errors; the architecture test reads csproj files, not assembly references (the compiler drops unused references). Smoke test `ApiHostSmokeTests` added although the Plan row does not list it: proves the in-process host boots; replaced by `/health` tests in Phase 3. | NUnit 5.0.0; IConfiguration parameter now; assembly-reference based test | Minimal and inside the approved Plan; reviewer nits from the Phase 0 verification. |

| 13 | 2026-12-13 | Phase 1 domain design (all inside the Plan's Phase 1 row): (a) the aggregate rejects with a small `ChangeResult` enum (`Applied`, `NotAllowedInStatus`, `DocumentLimitExceeded`), Application maps it to 409/400; no `Result<T>` in Domain; (b) `AddDocuments` checks the 20-document limit before the status, because an invalid body (400) is answered before a disallowed status (409); (c) `IntakeData` is a parameter object for already-validated input; (d) time is a parameter (`DateTimeOffset nowUtc`), the Domain has no clock; (e) `History` is a list on the aggregate, ordered by version; each applied change increments `Version` and appends exactly one entry; rejected changes change nothing; (f) the originally submitted documents are stored separately (`SubmittedDocuments`) for idempotent comparison; the equivalence comparison itself is deferred to Phase 4 (YAGNI); (g) `RoutingConfiguration.For(default, override?, alwaysExpert)` resolves the threshold; the database lookup is Phase 2; (h) `.editorconfig` also disables CA1861 (constant array arguments) in tests, where it only adds noise; (i) `MissingDocuments` has one source, `AssessmentRequest.MissingDocuments` (via `RoutingPolicy.MissingDocuments`); `RoutingDecision` carries only route and reason. | `Result<T>` in Domain; exceptions for rejections; equivalence in Domain now; fixing CA1861 in tests | Simplest correct design; domain stays free of HTTP and persistence concepts. `IntakeData` and `ChangeResult` are not named in the Plan (arch-reviewer NIT), recorded here. |

Previously open decisions (.NET version, DB engine, ORM, migrations, idempotency, outbox, cursor, error codes, routingReason, triggers, test approach) are now settled by decision #4 and the user's stack choice (.NET 10, PostgreSQL, EF Core, Testcontainers).

## Time tracking

Hard limit: **8 hours** of actual work across all sessions (planning, implementation, testing, documentation). Warn at 7h, stop at 8h.

Rule: at the first and the last command of each working turn run `date`. Minutes for the turn = last minus first, rounded up to whole minutes, minimum 1. End = the last `date` output. Time before the turn's first `date` (reading the prompt) and idle gaps between turns are not counted. Never estimated from file timestamps. Rows are chronological.

| Date | Prompt | Start | End | Category | Minutes | Notes |
|---|---|---|---|---|---|---|
| 2026-12-13 | 1-2 | n/a | 11:56 | Planning/docs | 14 (unmeasured) | Read PDF, created config + docs, git init, before measured tracking began. Estimated from the PDF's file time; counted conservatively and kept separate. |
| 2026-12-13 | 3 | 11:59:05 | 11:59:14 | Docs/git | 1 | PDF excluded, tracking rules, first commit. |
| 2026-12-13 | 4-5 | 12:07:18 | 12:09:22 | Planning | 3 | Environment check, plan, `docs/Plan.md`. (Corrected from 2: 2m04s rounds up.) |
| 2026-12-13 | 6 | 12:20:40 | 12:22:17 | Docs/analysis | 2 | Business logic, requirements, cross-check. (Corrected: end was logged 12:22:30 earlier.) |
| 2026-12-13 | 7 | 12:34:42 | 12:37:04 | Docs/analysis | 3 | Approvals, amendments, migration-lock check, log repair, commit. |
| 2026-12-13 | 8-9 | 12:38:59 | 12:42:02 | Setup/analysis | 4 | Environment check, skills/agents/rules/scripts, negative tests, agent dry run, docs, commit. |
| 2026-12-13 | 10 | 12:50:13 | 12:52:10 | Implementation (Phase 0) | 2 | Scaffolding, architecture + smoke tests, verify-phase 0 with both agents, docs. |
| 2026-12-13 | 11 | 12:57:43 | 12:59:26 | Verification (Phase 0) | 2 | Re-ran build, tests, scripts, documentation checks and two fallback read-only reviewers. |
| 2026-12-13 | 12 | 13:03:21 | 13:06:36 | Implementation (Phase 1) | 4 | Routing, aggregate, lifecycle, documents, 54 tests, verify-phase 1 with both agents, docs. |

**Total so far: 0h 35m of 8h 00m** (14m unmeasured baseline + measured)

## Scope cuts

None yet (after Phase 1). Record every deliberate cut here, with the reason (feeds the README).

## AI mistakes caught

The README needs at least one; candidates recorded as they happened (all 2026-12-13):

1. **EF Core migration lock misdescribed.** The AI wrote in the Plan that EF Core 9+ takes a Postgres *advisory* lock, so concurrent instance start-up was safe. Caught when the user asked to verify migration locking: Microsoft's docs describe an exclusive lock (Npgsql: a table lock) and it is skipped if the caller wraps migration in a transaction. Plan corrected and a concurrent-migration test added.
2. **Plan arithmetic.** The Plan said phases total 6h 25m; its own table summed to 6h 05m. Caught during the Prompt 7 review of the log and plan.
3. **Wrong time-log end time.** The AI logged 12:30 where the measured end was 12:22. Caught by the AI on re-reading the `date` outputs; the log was corrected, and the rule is now explicit (End = last `date` output).
4. **Silent no-op check in `scripts/check-architecture.sh`.** The forbidden-package check never fired because `grep` returned status 2 for a missing path and `set -o pipefail` turned the `if` false. Caught by a negative test (a scratch copy with planted violations caught 6 of 7); fixed to search only existing paths and retested.
5. **Project agents are not hot-loaded.** The AI assumed new `.claude/agents` files could be invoked at once; the Agent tool reported them as unknown in the running session. They load at the next session start; meanwhile `/verify-phase` is verified by dry run through a general-purpose agent.

6. **Script and test disagreed (Phase 0).** `scripts/check-architecture.sh` allowed IntegrationTests to reference Application and Domain; the Plan and `DependencyRulesTests` allow only Api and Infrastructure. Caught by the bl-verifier agent; script aligned to the Plan.
7. **Circular reference is not a test.** The first planted violation (Domain -> Application) failed in the compiler, so it did not prove the architecture test; a compiling violation (Api -> Domain) was used instead and the test failed as intended.
8. **Two wrong tests, not wrong code (Phase 1).** A document-rejection test asserted that the photo was absent although the fixture already held one, and an exception test used an exact-type constraint for a derived exception. Both failed on first run and were fixed in the tests; the domain was right.
9. **Duplicated value (Phase 1).** The AI first put `MissingDocuments` both in `RoutingDecision` and on the aggregate; arch-reviewer flagged the duplicate and it was removed.

## Git commit history

Repository initialized 2026-12-13 on branch `main`. The hash of a commit is recorded in the log by the *next* commit (a commit cannot contain its own hash).

| Date | Commit | Message |
|---|---|---|
| 2026-12-13 | c2d6ceb | chore: initialize project documentation and development workflow |
| 2026-12-13 | (hash recorded by the next commit) | docs: add plan, business logic and requirements; approve amendments |
