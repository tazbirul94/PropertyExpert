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
| 2026-12-13 | 13 | Phase 2: persistence + Testcontainers | Infrastructure: `AppDbContext`, entity mappings (aggregate with owned append-only history keyed by (request, version), concurrency token on `version`, `text[]` for submitted and current documents, unique `(corporation_id, external_order_id)`, keyset-pagination index, FKs), corporation config tables, snake_case columns, `InitialCreate` migration (hand-written trigger `assessment_request_history` append-only + seed A/B, 3 countries, override, expert types, hashed dev keys, webhook URLs), `MigrateDatabaseAsync` at API startup, `AddInfrastructure(connectionString)`. Domain: private ORM constructor. Tests: `PostgresFixture` (postgres:17-alpine via Testcontainers), `TestApiFactory` (FakeTimeProvider), seed, persistence (round trip, original intake data, tenant-scoped unique constraint, FK, optimistic concurrency, history trigger and PK) and migration-race tests (8 parallel x 3 rounds). 80 tests green (58 unit, 22 integration), 0 warnings. 40 of 74 BL rules cited by tests. `/verify-phase 2`: arch-reviewer PASS, bl-verifier PASS (no blockers); applied their findings: outbox deferral logged (decision 14k), Plan decision 11 text cleaned, log table fixed, BL-17 persistence test added. Awaiting commit approval. |
| 2026-12-13 | 14 | Refactor: one top-level type per file | 23 top-level types in 5 files (`Vocabulary.cs`, `CorporationEntities.cs`, `CorporationConfigurations.cs`, plus extras in `AssessmentRequest.cs`, `RoutingPolicy.cs`) split into one file per type, file named after the type; namespaces and logic unchanged; lost file-level comments kept as XML docs on the types. Convention added to `CLAUDE.md`, `.claude/rules/architecture.md` and `testing.md`, `arch-reviewer`; enforced by a new check in `scripts/check-architecture.sh` (tested with planted violations: two types in one file, wrong file name). Build 0 warnings, 80 tests green, `/verify-phase 2` rerun: arch-reviewer PASS, bl-verifier PASS. Awaiting commit approval (together with or separate from Phase 2). |
| 2026-12-13 | 15 | Refactor: aggregate encapsulation | `AssessmentRequest` returned its private `List<T>` fields as `IReadOnlyList<T>`, so any caller could cast and mutate documents or history, bypassing version, history and the 20-document limit. Now `SubmittedDocuments`, `Documents` and `History` are private lists exposed via `.AsReadOnly()`; `SubmittedDocuments` got an explicit backing field (EF mapped by field). Business behaviour unchanged. 6 new tests (`AggregateEncapsulationTests`: cast-and-mutate throws, caller list changed after Create/AddDocuments changes nothing); two failed before the fix. Rule written once in `.claude/rules/architecture.md`; referenced from `CLAUDE.md`, `testing.md`, `arch-reviewer` (new read-the-code encapsulation check), `implement-phase`, `verify-phase` (blocker). |
| 2026-12-13 | 16 | Phase 3: API foundation + compose | Api: `ApiKeyAuthenticationHandler` (SHA-256 lookup through `ICorporationDirectory`, corporation id claim, 401 problem with `WWW-Authenticate`), fallback authorization policy (every endpoint needs a key unless it opts out: `/health`, `/openapi/v1.json`), `CorrelationIdMiddleware` (safe `X-Correlation-Id` in/out, trace identifier, logging scope), problem details for every error with stable `code` and `traceId` (status pages + exception handler, no leaked details), `/health` (`DatabaseHealthCheck` through the `IDatabaseProbe` port, 503 when unreachable), OpenAPI (`ApiDocumentTransformer`: API-key scheme, hand-parsed body schemas from documentation-only records with enum values from the Domain enums, problem shape), JSON console logs with scopes. `Dockerfile`, `docker-compose.yml` (db with healthcheck, API, echo webhook receiver `mendhak/http-https-echo:43`), `.env.example`, `.dockerignore`. 27 new integration tests (113 total, 0 warnings). Verified by hand: `docker compose up -d --build` works, seeded corporations present, `/health` 200, 401 problem with correlation id, JSON logs carry `CorrelationId`; with port 8080 occupied and `--scale api=2` the API chose 8081 and 8082 and both instances migrated and started without errors. `/verify-phase 3`: arch-reviewer PASS; bl-verifier FAIL on two points: NFR-04 (the reviewer did not run compose; I ran it by hand, results above) and the [ASSUMED] codes `internal_error`/`error`, which need your approval. Awaiting commit approval. |
| 2026-12-13 | 17 | Phase 3 follow-up (user decisions) | `internal_error` and `error` approved (BL-88 now [APPROVED]); NFR-04/NFR-17 accepted as manually verified, commands and results recorded in "Manual verification"; `/verify-phase` and `bl-verifier` accept such records; MVC enum converter configured (`AddControllers().AddJsonOptions`) with a failing-first test (`ControllerResponses_SerializeEnumsByName`); remaining OpenAPI per-operation contracts added to the Plan rows of Phases 4, 5 and 6 and to T-15. 115 tests green (added a test for the `error` fallback code). Authentication behaviour unchanged. `/verify-phase 3` rerun: arch-reviewer PASS, bl-verifier PASS (only gap: 413 `payload_too_large` is tested in Phase 4 with the body limit). |
| 2026-12-13 | 18 | Phase 4: intake | Application: `Result<T>`/`Results`/`AppError`/`ErrorKind`/`FieldError`, `IntakeParser` (pure, all-errors collector, every BL-20..27 rule; `ValidateCountry` for BL-10/24), `CreateAssessmentRequestHandler` (parse, validate, idempotency 201/200/409, race loser re-reads the winner), `GetAssessmentRequestHandler`, `IAssessmentRequestRepository`, `ICorporationDirectory.FindCountryAsync`. Domain: `AssessmentRequest.IsEquivalentTo` (BL-41/42). Infrastructure: `AssessmentRequestRepository` (`TryAddAsync` = one SaveChanges, unique index 23505 -> false), `CorporationDirectory.FindCountryAsync` (no cache, BL-17). Api: thin `AssessmentRequestsController` (POST + GET {id}), `BoundedBodyReader` (64 KiB, 413), `ProblemExtensions`, `AssessmentRequestResponse`, ETag/Location, `DocumentedRequestBody` + `ApiOperationTransformer` (OpenAPI request body, headers). 22 unit and 29 new integration tests + repository tests: routing matrix through HTTP, validation matrix, 50 parallel identical requests across two API instances (exactly one 201, one row, one history row), parallel conflicting requests, tenant isolation, BL-17 config change, BL-42 original data, OpenAPI operations. 268 tests green. Built-in `/code-review`: 1 important finding fixed, 2 nits answered (see decisions). `/verify-phase 4`: arch-reviewer PASS, bl-verifier PASS; applied the DRY findings (`JsonBody` and `RequestLimits` shared for Phase 5). Open for the user: approve decision 19 g/h (no `[Consumes]`, deviation from Plan 13a) and BL-28 ([ASSUMED] unstorable text is a field error). Awaiting commit approval. |
| 2026-12-13 | 19 | Handoff skill | `/handoff` skill (`.claude/skills/handoff`) created and run: `docs/handoff.md` written from the real state (HEAD `604b7aa`, 268 tests, phase table, pending decisions, Phase 5 risks, resume prompt); reconciled stale documents (git history table now lists all 8 commits, `CLAUDE.md` status said Phases 2-4 uncommitted, Plan row 5 held Phase 4's OpenAPI task), `CLAUDE.md` map and workflow table point to the handoff; BL-28 tests now cite BL-28. Nothing committed. |
| 2026-12-13 | 20 | Decisions after Phase 4 | `[Consumes]` removal approved (Plan 13a updated; the contract test now asserts the body is documented as `application/json` only); BL-28 approved (`[APPROVED]`); `/handoff` rewritten to be project-independent (commands and docs are discovered from `CLAUDE.md`, no repeated checks of other skills); **found that no outbox event is persisted** (the only mention in `src/` is a comment): intake ships without BL-90/BL-91; Plan changed so Phase 5 writes the events transactionally for creation (retrofit) and status changes, Phase 7 keeps delivery; budgets moved (Phase 5 0:50 to 1:15, Phase 7 1:05 to 0:40, total 6h 30m unchanged); `docs/handoff.md` regenerated. Nothing committed, Phase 5 not started. |
| 2026-12-13 | 21 | Handoff rerun | `/handoff` run again: HEAD `a778345`, tree clean apart from this turn's log entries, 268 tests green, architecture OK, 58 of 75 BL rules cited, no open approval except OP-01; git history table gained `a778345`; `docs/handoff.md` regenerated. Nothing committed. |
| 2026-12-13 | 22 | Phase 5: lifecycle + transactional outbox | `AddOutbox` migration (complete `outbox_events` table of decision 9, unique `(request_id, sequence)`); `AssessmentRequestRepository` is the single place that stores a change: request, history rows and one event per history entry with `StatusChanged` leave in one `SaveChanges` (creation, transitions, status-changing document addition; none for plain additions, replays, conflicts or failed changes); `TrySaveChangesAsync` maps both race losers (`DbUpdateConcurrencyException`, duplicate history/outbox key) to 412. Application: `ChangeGuard` (404, 428, 412), `AddDocumentsHandler`, `TransitionHandler`, `GetHistoryHandler`, `ETag` (moved from Api), `JsonFields` + `DocumentList` extracted from `IntakeParser`. Api: documents, transitions and history endpoints, `ErrorKind` 428/412, `[RequiresIfMatch]` for OpenAPI. 57 new integration tests (documents, transitions, preconditions and order of checks, parallel changes, history, outbox, OpenAPI); 136 unit + 195 integration = 331 green at that point (346 after the follow-up). First verify-phase 5: bl-verifier PASS; arch-reviewer FAIL on the unlogged advisory lock; built-in `/code-review`: 6 nits. |
| 2026-12-13 | 23 | Phase 5 follow-up (user decisions) | OP-05 approved and the lock hardened (non-pooled lock connection, explicit unlock that cannot mask the migration error, 5 minute wait, `MigrationLockTests`); OP-04 decided as the strict order (413 after 401, 404, 428, 412; `BodyReader` delegate, `BodyLimitOrderTests`, BL-89 approved); snapshot `ProductVersion` aligned to 10.0.15; "Approved decisions" table rewritten as decision records with an index (decisions 1-22 plus upcoming 23-26); workflow files updated to the record format. |
| 2026-12-13 | 24 | Handoff | `/handoff` run: HEAD `2e37f17` (Phase 5), tree clean, 346 tests green; CLAUDE.md status and the commit table reconciled; `docs/handoff.md` rewritten. |
| 2026-12-13 | 25 | Phase 6: reading (list, filters, keyset pagination) | `GET /api/assessment-requests`: `ListQueryParser` (BL-83, every failing parameter reported together, `invalid_filter`), `PageCursor` (base64url `{ticks}.{id}`), `ListAssessmentRequestsHandler` (fetches `pageSize + 1` to know whether a next page exists), `AssessmentRequestRepository.ListAsync` (tenant-scoped, keyset on `(created_at_utc, id)` descending, history not loaded), thin controller action, OpenAPI contract for the list (T-15). 53 new tests (183 unit + 242 integration = 425 green): parser and cursor, filters, tenant isolation (also a foreign cursor), inclusive/exclusive bounds, same-instant rows, 30 parallel inserts, inserts between pages and in parallel with the walk. Mutation check: removing the id tiebreaker fails three pagination tests. Verification: build 0 warnings, 425 tests green, architecture script OK, bl-verifier PASS, arch-reviewer PASS. Awaiting commit approval. Follow-up (Prompt 26): empty and repeated query parameters are `400`, aggregated (decision 23e, BL-83, GP-13). |
| 2026-12-13 | 26 | Phase 6 follow-up (user decision) | Empty and repeated query parameters are `400 invalid_filter` for every supported parameter, all failures aggregated (decision 23e, BL-83, GP-13); 457 tests green; `/verify-phase 6` rerun: bl-verifier PASS, arch-reviewer PASS. Awaiting commit approval. |
| 2026-12-13 | 27 | Workflow fix | Final-state rule added (decision 24, AI mistake 24): `.claude/skills/verify-phase/final-state-rule.md` linked from both skills and `CLAUDE.md`, `scripts/code-fingerprint.sh`. Final checks run under the new rule: build 0 warnings, 457 tests green, architecture OK, fingerprint unchanged since the last test run. Awaiting commit approval. |
| 2026-12-13 | 28 | Folder structure by responsibility (decision 25) | `Application/AssessmentRequests/` split into `Intake/`, `Lifecycle/`, `Queries/`, `Validation/` (root keeps the repository port, errors, ETag); `Api/AssessmentRequests/Contracts/` holds bodies and responses; namespaces = folders; moves only, no behaviour change. Rules, CLAUDE.md layout and Plan updated. Under the final-state rule: build 0 warnings, 457 tests green, architecture OK, `/verify-phase 6` bl-verifier PASS and arch-reviewer PASS; the reviewer NIT (read-only list in the single-page branch) was applied afterwards and the build, full tests and architecture script were rerun, fingerprint `c9fcbbcb` unchanged to the verdict. Awaiting commit approval. |

## Decisions

How decisions are recorded (the workflow rule is in [CLAUDE.md](../CLAUDE.md), "Working rules"): one **decision record** per decision or per phase's group of decisions, numbered, never renumbered, because other documents cite them ("decision 20", "19 g"). A record holds **Status**, **Context**, **Options and trade-offs**, **Decision and reasoning** and **Refs**. It points to the Plan (design), the BL/FR ids (behaviour) and the prompts, and does not copy them. A superseded decision stays, marked with the decision that replaced it. Statuses: *Approved* (by the user, a prompt is cited), *Within Plan* (inside an approved Plan row, no new approval needed), *Superseded*, *Upcoming* (not decided yet) and *Open* (waiting for the user).

### Index

| # | Title | Status | Refs |
|---|---|---|---|
| 1 | Project name and documentation layout | Approved | Prompt 1 |
| 2 | Working rules: step by step, no commit without approval, 8 h limit | Approved | Prompt 2, CLAUDE.md |
| 3 | PDF stays local; measured time only | Approved | Prompt 3 |
| 4 | The implementation Plan and its seven design choices | Approved | Plan "Decisions to approve", Prompts 4-5 |
| 5 | History is append-only (DB trigger) and ordered by version | Approved | BL-76, BL-79, BL-79a, Plan 8 |
| 6 | Error codes, anonymous health and OpenAPI, assumptions approved | Approved | BL-06, BL-88, Prompt 7 |
| 7 | Outbox attempts count failures only; lease token; per-corporation fairness | Approved | BL-93a, BL-100, BL-101, Plan 9 |
| 8 | Amounts, numeric limits and the 64 KiB body limit | Approved | BL-25, section 12 |
| 9 | Configurable Docker ports, OpenAPI for manual bodies, migration lock check | Approved | Plan 11, 13a, 14 |
| 10 | One workflow: `/implement-phase`, `/verify-phase`, two read-only reviewers | Approved | CLAUDE.md "Workflow" |
| 11 | Prompt log headings carry date and time | Approved | Prompt 9 |
| 12 | Phase 0 tooling and package choices | Within Plan | Plan "Dependencies" |
| 13 | Phase 1 domain design | Within Plan | BL-50..BL-64 |
| 14 | Phase 2 persistence design (14k superseded by 20) | Within Plan | Plan 2, 6, 7, 8, 11 |
| 15 | One top-level type per file | Approved | Prompt 14, `.claude/rules/architecture.md` |
| 16 | Aggregate encapsulation | Approved | Prompt 15, `.claude/rules/architecture.md` |
| 17 | Phase 3 API foundation design (17i approved by 18) | Within Plan | Plan 4, 5, 12, 13a, 14 |
| 18 | Decisions after Phase 3 verification | Approved | Prompt 17 |
| 19 | Phase 4 intake design (19g approved by 20) | Within Plan | BL-20..BL-45, Plan 1, 3, 4 |
| 20 | Decisions after Phase 4: no `[Consumes]`, BL-28, outbox writes move to Phase 5 | Approved | Prompt 20, Plan 9 |
| 21 | Phase 5 design: lifecycle, preconditions, transactional outbox | Within Plan | BL-51..BL-79, BL-90, BL-91 |
| 22 | Decisions after Phase 5 verification: migration lock, body-limit order, snapshot | Approved | Prompt 23, BL-89, OP-04, OP-05 |
| 23 | Phase 6 reading design | Within Plan | Plan 10, BL-81..BL-83 |
| 24 | Final-state rule for verification | Approved | Prompt 27, AI mistake 24 |
| 25 | Application and Api folder structure by responsibility | Approved | Prompt 28 |
| 26-28 | Upcoming (Phases 7-8 and the deadline) | Upcoming / Open | see the end of this section |

### Decision 1: Project name and documentation layout
**Status:** Approved (2026-12-13, Prompt 1). **Context:** a take-home task with a live interview, so everything must be explainable. **Options:** any name or layout. **Decision:** project `DamageAssessment`; `CLAUDE.md` plus `docs/` as the documentation map. **Why:** the user asked for it; one place per kind of fact avoids duplication.

### Decision 2: Working rules
**Status:** Approved (Prompt 2). **Context:** the interview needs a readable history and honest effort. **Options:** free-running implementation vs approval gates. **Trade-off:** gates cost a little time but keep the author in control of every irreversible step. **Decision:** step by step; verify each step; never commit or push without approval; ask before major architectural decisions or breaking changes; hard limit 8 h with measured time (warn 7 h, stop 8 h). **Refs:** CLAUDE.md "Working rules".

### Decision 3: PDF stays local; time is measured
**Status:** Approved (Prompt 3). **Options:** commit the PDF; estimate time from file dates. **Decision:** PDF git-ignored (`git add -f` forbidden); time measured with `date` via `scripts/turn-time.sh`; unmeasured time is labelled. **Why:** the task text is not ours to publish; estimates are not evidence.

### Decision 4: The implementation Plan
**Status:** Approved (Prompts 4-5). **Context:** [Plan.md](Plan.md) lists the design choices. **Options and trade-offs** (all rejected alternatives are in the Plan): `xmin` ETag (opaque, ties the ETag to storage) vs an explicit version column; FluentValidation (extra package, few rules) vs a hand-written all-errors parser; a separate migrator container vs startup migration; an ordered outbox (head-of-line blocking) vs `SKIP LOCKED` with a `sequence` field; Serilog and MediatR (extra packages, no need). **Decision:** the Plan as written. **Why:** simplicity and correctness under concurrency. **Later change:** the migration-lock claim was corrected in decision 22.

### Decision 5: History is append-only and ordered by version
**Status:** Approved (Prompt 7). **Context:** the PDF says history is never updated or deleted; timestamps can tie or skew. **Options:** a code-only guard; ordering by time. **Trade-off:** a trigger needs a migration and `TRUNCATE` is not covered (production roles must not have it; README). **Decision:** a database trigger rejects UPDATE and DELETE; entries are keyed and ordered by request version. **Refs:** BL-76, BL-79, BL-79a, Plan 8.

### Decision 6: Error codes, anonymous endpoints, assumptions
**Status:** Approved (Prompt 7). **Decision:** `validation_failed` for body problems, `invalid_filter` for query problems, `payload_too_large`; `/health` and `/openapi/v1.json` anonymous; all former `[ASSUMED]` rules became `[APPROVED]` (findings IN-03, IN-04, GP-01..12). **Refs:** BL-06, BL-88, requirements section 6.

### Decision 7: Outbox attempt counting and fairness
**Status:** Approved (Prompt 7). **Context:** a crash must not burn delivery attempts; one slow corporation must not delay others. **Options:** count leases as attempts (rejected by the user). **Trade-off:** a poison event that crashes the process is retried forever (visible through `claim_count`). **Decision:** only recorded failures count; a lease token protects results; claiming and concurrency caps are per corporation. **Refs:** BL-93a, BL-100, BL-101, Plan 9.

### Decision 8: Amounts, numeric limits, body limit
**Status:** Approved. **Decision:** trailing zeros accepted for amounts; every numeric limit documented in business-logic section 12; request bodies over 64 KiB are refused. **Why:** extreme values must be 400, never 500. **Refs:** BL-25, BL-28.

### Decision 9: Docker ports, OpenAPI documentation records, migration lock
**Status:** Approved. **Decision:** host ports configurable (API range 8080-8089, DB 127.0.0.1:5433); documentation-only records describe the hand-parsed bodies, with a contract test; the built-in EF migration lock was to be verified by a concurrent-migration test with `pg_advisory_lock` as the fallback. **Refs:** Plan 11, 13a, 14. **Later change:** the fallback became necessary (decision 22).

### Decision 10: One workflow
**Status:** Approved. **Options:** install Superpowers or GSD; one agent per role; hooks. **Trade-off:** fewer moving parts and less budget spent vs fewer automated helpers. **Decision:** `/implement-phase` is the only loop, `/verify-phase` the only verification (scripts plus the read-only `bl-verifier` and `arch-reviewer`), built-in `/code-review` for phases 4, 5, 7, `/simplify` for phase 8; rules load by path; commit, push, `git add -f` and `docker compose down -v` always ask. **Refs:** CLAUDE.md "Workflow".

### Decision 11: Prompt log format
**Status:** Approved (Prompt 9). Headings are `## Prompt N: YYYY-MM-DD HH:MM:SS`; prompts are verbatim and never edited.

### Decision 12: Phase 0 tooling and package choices
**Status:** Within Plan. **Context:** the Plan names packages without versions. **Options:** NUnit 5.0.0 vs 4.6.1; an `IConfiguration` parameter now vs later; an assembly-reference architecture test vs a `.csproj` reader. **Decision:** NUnit 4.6.1, NUnit3TestAdapter 6.4.0, Test.Sdk 18.13.0, Mvc.Testing 10.0.16, DI abstractions 10.0.16 in Application; `AddInfrastructure()` takes no configuration yet; the architecture test reads `.csproj` files (the compiler drops unused references); CA1707 disabled in tests for `Method_Scenario_Expected`; a smoke test proves the host boots. **Why:** the proven line and the smallest surface; reviewer nits from the Phase 0 verification.

### Decision 13: Phase 1 domain design
**Status:** Within Plan (`IntakeData` and `ChangeResult` are not named in the Plan; recorded here after an arch-reviewer note).
- (a) The aggregate rejects with a small `ChangeResult` enum, Application maps it to 409/400. Alternative: `Result<T>` or exceptions in Domain, which would pull application concepts into the domain.
- (b) `AddDocuments` checks the 20-document limit before the status, because an invalid body (400) precedes a disallowed status (409) (BL-63).
- (c) `IntakeData` is a parameter object for validated input. (d) Time is a parameter; the Domain has no clock.
- (e) Each applied change increments `Version` and appends exactly one history entry; a rejected change changes nothing.
- (f) The submitted documents are stored separately for idempotent comparison; the comparison itself came in Phase 4 (YAGNI).
- (g) `RoutingConfiguration.For` resolves the threshold. (h) CA1861 disabled in tests (noise). (i) `MissingDocuments` has one source, the aggregate.

### Decision 14: Phase 2 persistence design
**Status:** Within Plan; **14k superseded by decision 20**.
- (a) EF maps the aggregate directly (private ORM constructor). Alternative: a separate persistence model plus mapper, which doubles the types for no gain here.
- (b) Corporation configuration is plain Infrastructure entities read through Application ports.
- (c) Seed and trigger are SQL inside the migration, not `HasData`, so configuration stays changeable by SQL without model drift.
- (d) Development API keys are SHA-256 hashes; fixed corporation ids `a000...0a` and `b000...0b`. (e) `AddInfrastructure(string connectionString)`; the API fails fast without it. (f) `TimeProvider.System` in Program, `FakeTimeProvider` in tests.
- (g) Packages: Npgsql EF provider 10.0.4, EF Design 10.0.15 (10.0.16 broke assembly versions), Testcontainers.PostgreSql 4.17.0, TimeProvider.Testing 10.11.1. (h) `dotnet ef` uses the Infrastructure project as startup project with a design-time factory; no tool manifest (global `dotnet-ef` 10.0.12). (i) Migrations are `generated_code` in `.editorconfig`.
- (j) The migration-lock fallback was "not needed" (the test passed with one migration); **corrected in decision 22**.
- (k) `outbox_events` deliberately absent from `InitialCreate` (no unused schema); **superseded by decision 20** (built in Phase 5).

### Decision 15: One top-level type per file
**Status:** Approved (Prompt 14). **Options:** convention by review only. **Decision:** applies to `src/` and `tests/`; exempt: generated code, EF `Migrations/`, `Program.cs`; enforced by `scripts/check-architecture.sh` and `arch-reviewer`. **Why:** a script catches it every phase without relying on memory.

### Decision 16: Aggregate encapsulation
**Status:** Approved (Prompt 15). **Context:** the aggregate returned its `List<T>` fields as `IReadOnlyList<T>` (AI mistake 14). **Options:** a defensive copy on every read; immutable collection types (a package). **Decision:** private collections exposed as `AsReadOnly()`, copy-in, private setters, guard clauses, a mutation test per exposed collection. **Why:** `AsReadOnly()` is BCL-only and cannot be cast back to the list.

### Decision 17: Phase 3 API foundation design
**Status:** Within Plan; **17i approved by decision 18**.
- (a) Secure by default: a fallback authorization policy requires a key everywhere; only `/health` and `/openapi/v1.json` are anonymous. Consequence: an unauthenticated request to an unknown route is 401, not 404 (routes are not revealed).
- (b) Application gets only what the phase uses (YAGNI); `Result<T>` waits for the first handler. (c) `IDatabaseProbe` exists because Api must not touch `DbContext`.
- (d) New package `Microsoft.AspNetCore.OpenApi` 10.0.16; no health-check package. (e) The correlation id is `TraceIdentifier`; accepted characters are letters, digits, `-`, `_`, `.` up to 64.
- (f) JSON console formatter from `appsettings.json`; startup lines have no correlation id. (g) Compose: postgres 17-alpine with a healthcheck, echo receiver pinned to `43`, no API healthcheck (the image has no curl).
- (h) OpenAPI split: document-level parts now, per-operation parts with the endpoints in Phases 4-6. (i) `internal_error` and `error` codes added for BL-87 (needed approval). (j) The 64 KiB limit arrives with the Phase 4 parser.
**Rejected:** Swashbuckle, model-bound problem details, a global filter instead of a fallback policy.

### Decision 18: Decisions after Phase 3 verification
**Status:** Approved (Prompt 17). (a) `internal_error` and `error` approved. (b) Manual verification is allowed where the user approves it (NFR-04, NFR-17), with the commands and results recorded in "Manual verification" and repeated when the covered code changes. (c) 401 for unauthenticated unknown routes stays. (d) OpenAPI operations completed in Phases 4-6. (e) The MVC enum converter is configured. **Options rejected:** a compose smoke test inside the suite (Docker-in-Docker cost).

### Decision 19: Phase 4 intake design
**Status:** Within Plan; **19g approved by decision 20**.
- (a) `Result<T>`, `AppError` and `ErrorKind` arrive with the first handler; the Api maps kind to status in one place.
- (b) The controller reads bytes (HTTP concern: 64 KiB, 413); Application parses them (`invalid_json`, `validation_failed` with `errors`).
- (c) Validation runs before the idempotency lookup (BL-44): a retry that no longer validates is 400, not 200 (README).
- (d) Equivalence is `IsEquivalentTo` on the aggregate (original fields, documents as a set).
- (e) Duplicates are decided by the unique index (SQLSTATE 23505): the repository returns false and the handler re-reads the winner. An in-process lock was rejected (BL-45 across instances).
- (f) Ids are `Guid.CreateVersion7(now)`. (g) No `[Consumes]`: a 415 would pre-empt the order of checks; the body is read as JSON whatever the Content-Type. (h) MVC value providers are limited to route and query values (the form provider swallowed the body).
- (i) Text PostgreSQL cannot store (NUL, lone surrogates) is a field error (BL-28). (j) The 200 replay returns the current state and ETag (BL-43). (k) The create event arrives with the Phase 5 retrofit (see 20). (l) `JsonBody` and `RequestLimits` are shared by later endpoints.

### Decision 20: Decisions after Phase 4
**Status:** Approved (Prompt 20). (a) No `[Consumes]` on the create endpoint; the OpenAPI body is documented as JSON only and a contract test asserts it (deviation from the wording of Plan 13a). (b) BL-28 approved. (c) Outbox event persistence was found missing; **the Plan was amended**: Phase 5 builds `AddOutbox` and writes events in the same `SaveChanges` (creation retrofit, status changes, status-changing document additions); delivery stays in Phase 7. (d) `/handoff` stays project-independent. **Options and trade-off for (c):** write events in Phase 7 with delivery (an event not stored with its change can be lost, BL-91) vs a second migration for lease columns (the full table now avoids it). **Supersedes** 14k.

### Decision 21: Phase 5 design (lifecycle, preconditions, transactional outbox)
**Status:** Within Plan (Plan Phase 5 row, decisions 2, 8, 9, 13a).
- (a) Events are derived from the history entries added in this `SaveChanges` that changed the status, in the repository only, so no handler can forget one. Alternative: each handler adds its event (easy to forget).
- (b) `outbox_events` is created complete, with a unique `(request_id, sequence)` index so one change cannot store two events.
- (c) `ETag` formatting moved to Application: the 412 comparison is a use-case rule. (d) `ChangeGuard` holds 404, 428, 412; body and status follow in the handler.
- (e) An empty or blank `If-Match` is 428; any other mismatch is 412 (BL-72). (f) History is sorted by version in `GetHistoryHandler`, because the database returns an owned collection in no guaranteed order.
- (g) `[RequiresIfMatch]` is documentation only. (h, i) were raised for approval and are decided in decision 22.
- (j) Both race losers (concurrency exception, duplicate history or outbox key) map to 412, matching only those constraint names so an unrelated unique violation surfaces as 500.
- (k) `JsonFields` and `DocumentList` were extracted from `IntakeParser` so intake and the new bodies share one set of readers (DRY).

### Decision 22: Decisions after Phase 5 verification
**Status:** Approved (Prompt 23).
- **(a) Migration lock (OP-05, Plan 11 corrected).** *Context:* the Phase 2 claim "EF's lock is sufficient" held for one migration; with `AddOutbox` the concurrent-migration test failed with `42P07 relation "outbox_events" already exists` (an instance reads the applied list before it waits for EF's lock). *Options:* rely on EF's lock (fails); a separate migrator container (more moving parts, a deploy-order dependency); an advisory lock (one SQL call). *Decision:* `pg_advisory_lock` around `MigrateAsync`. *Session management:* the lock lives on its own **non-pooled** connection (closing it ends the session, so a failed unlock or a crash cannot leave a pooled connection holding the lock; the first version, which pooled, deadlocked every round); explicit unlock in `finally`, whose failure never replaces the migration's own exception; a 5 minute wait limit instead of the 30 s command default; the token is honoured while waiting. *Trade-off:* one extra connection per starting instance. *Tests:* `MigrationLockTests` (free after success, free after a failed migration, a waiter blocks until release) and `MigrationTests` through the production path.
- **(b) Order of checks (OP-04).** *Context:* the first build read the body before the handler, so an oversized body to an unknown id answered 413 (BL-89 proposed as an exception). *Decision:* **keep the original order**: 401, 404, 428, 412, then 413, 400, 409. The handlers receive a `BodyReader` delegate and call it only after the preconditions; `BoundedBodyReader` still never buffers more than the limit (the `Content-Length` shortcut and a chunked-body test). *Trade-off:* a small delegate instead of a simpler "read first" controller. *Tests:* `BodyLimitOrderTests` (401, 404 unknown and foreign, 428, 412, 413, 413 beats 409 and 400, chunked). BL-89 is now `[APPROVED]` in the strict form.
- **(c) Migration snapshot version.** *Finding:* `InitialCreate.Designer.cs` said `ProductVersion 10.0.16`; the snapshot and `AddOutbox` said 10.0.15. The annotation is written by the EF runtime in use; `InitialCreate` was generated before EF Design was pinned to 10.0.15 (decision 14g). It is informational (EF identifies migrations by id; no SQL or schema depends on it). The global `dotnet-ef` tool (10.0.12) does not affect it (the 10.0.15 in `AddOutbox` came from the runtime). *Decision:* align the one annotation to 10.0.15 (metadata only, no schema change, no new migration); no tool upgrade (a global machine change). *Rule going forward:* generate migrations only with the packages pinned in `Directory.Packages.props`; a mixed value in a diff means they differed.

### Decision 23: Phase 6 reading design
**Status:** Within Plan (Plan Phase 6 row, decision 10, 13a); no approval needed, nothing left the Plan.
- (a) **Keyset, not OFFSET.** Order `(created_at_utc DESC, id DESC)` is total, so rows created at the same instant never swap places. The next page is "strictly older than the last item": `created < c OR (created = c AND id < cid)`. New requests sort before every cursor, so they cannot shift a page still to come. The existing index `(corporation_id, created_at_utc DESC, id DESC)` serves it. Alternative rejected: OFFSET (repeats or skips rows when data arrives).
- (b) **Cursor** is base64url of `{ticks}.{id}` (Plan 10), built from the values read back from the database, so PostgreSQL's microsecond precision cannot make a cursor point past its row. Decoding rejects non-base64, wrong shape, ticks outside `DateTime` range and non-GUIDs (`invalid_filter`, field `cursor`). Not signed: it carries no tenant data and every query is scoped by the caller's corporation, so a forged or foreign cursor can only select a position in the caller's own list (test: another tenant's cursor).
- (c) **`pageSize + 1` read** tells whether another page exists without a COUNT; a page that fills exactly gets `nextCursor: null`.
- (d) **Parameters are read from the raw query and parsed in `ListQueryParser`** (Plan 3 style), so every failing parameter is reported together with code `invalid_filter` instead of the framework's own binding error. Time must match an ISO 8601 shape with `Z` or an offset (BL-83): `DateTimeOffset.TryParse` alone would silently apply the server's time zone to a time without offset. `pageSize` above 100 is `400` (PDF table), not clamped.
- (e) **Empty and repeated parameters are `400 invalid_filter`** (changed in Prompt 26; my first build treated an empty one as absent and used the first of two values, which I raised as an open question). *Decision (user):* every supported parameter is gated the same way before its own format check: at most once, never empty, so a client bug cannot hide behind a result that looks right. All failures are aggregated, one entry per parameter. *Consequences:* (1) MVC model binding cannot do this (it drops empty values and cannot tell one value from two), so the action reads `Request.Query` itself and the parameters are documented to OpenAPI by `[DocumentedQueryParameter]` (same pattern as the hand-parsed bodies, decision 13a) instead of by bound action parameters; (2) `ListRequestsQuery` carries every value given (`IReadOnlyList<string>?`); (3) parameter names are case-insensitive and unsupported parameters are ignored (ASP.NET Core defaults, tested); (4) a literal `+` in an offset must be sent as `%2B`. BL-83 and requirements GP-13 updated. The list loads no history (`IgnoreAutoIncludes`, `AsNoTracking`): the response needs only fields on the row.
- (f) **Known limit (README, from Plan 10):** a transaction that commits late with an earlier `created_at_utc` than rows already listed can appear on a page already passed. The timestamp is taken by the application before the commit; a fix needs a commit-ordered sequence column, rejected as over-engineering for this scope.

### Decision 24: Final-state rule for verification
**Status:** Approved (Prompt 27).
- *Context:* see AI mistake 24. A reviewer fix was applied after both reviewers passed, only the build was run, and a verdict was reported. *Options:* (1) add a sentence to each skill (two copies drift); (2) one rule file linked from both skills (**chosen**); (3) also enforce with a script. *Decision:* option 2 plus a small helper, `scripts/code-fingerprint.sh`, because "no code changed since the last test run" is otherwise a claim the AI makes about itself; the hash makes it checkable (note it after the test run, compare before the verdict).
- *Rule (full text only in `.claude/skills/verify-phase/final-state-rule.md`):* build, full-solution tests and the architecture script run after the last code edit, reviewer and `/code-review` fixes included; no verdict, hand-over or commit request while the fingerprint differs; the verdict states the evidence.
- *Not done, on purpose:* the helper is not added to the `.claude/settings.json` allow list (the auto-mode classifier refused that edit as a change to the AI's own permissions); it asks for permission when first used, or the user can add `Bash(scripts/code-fingerprint.sh)` to the allow list.
- *Refs:* `/implement-phase` step 4 and 6, `/verify-phase` step 5.

### Decision 25: Application and Api folder structure by responsibility
**Status:** Approved (Prompt 28). A structure change only: no behaviour, schema or public API change.
- *Context:* after Phase 6, `Application/AssessmentRequests/` held 22 files and `Api/AssessmentRequests/` 11, mixing use cases, parsers, shared helpers and wire types.
- *Options:* (1) leave flat; (2) one folder per use case (about 8 folders of 1-2 files: too fine); (3) **group by responsibility**: `Intake/`, `Lifecycle/`, `Queries/`, `Validation/` (chosen, as requested); a folder per layer for every feature (rejected: Domain and Infrastructure have 2-9 files per feature, nothing to untangle yet, YAGNI).
- *Decision:* `Application/AssessmentRequests/`: **Intake/** (CreateAssessmentRequestHandler, IntakeOutcome), **Lifecycle/** (AddDocumentsHandler, TransitionHandler, ChangeGuard, BodyReader), **Queries/** (Get, GetHistory, ListAssessmentRequestsHandler, AssessmentRequestPage), **Validation/** (IntakeParser, ParsedIntake, ListQueryParser, ListRequestsQuery, RequestFilter, PageCursor, JsonFields, JsonBody, DocumentList). The root keeps only what several folders share: `IAssessmentRequestRepository`, `AssessmentRequestErrors`, `ETag`. `Api/AssessmentRequests/Contracts/` holds the three body documentation records and four response records; the controller stays one level up. Namespace = folder. No new type, interface or package.
- *Reasoning:* a parser and the value it produces change together, so `RequestFilter`, `ListRequestsQuery` and `PageCursor` live with `ListQueryParser` (otherwise Queries and Validation would depend on each other in a cycle); the dependency now runs one way (Intake, Lifecycle, Queries use Validation; Validation uses none). The repository port in the root names `RequestFilter` from Validation: accepted, a port may speak the language of the validated query. `ETag` stayed in the root because intake, reads and changes all use it. Unit and integration tests keep their folders (only `using` lines changed); mirroring them was not asked for and would be churn.
- *Verified:* behaviour untouched by construction (moves, namespace and `using` edits only; git detects the files as renames); build, the full suite and `/verify-phase 6` rerun under the final-state rule. Rules updated: `.claude/rules/architecture.md`, `CLAUDE.md` layout, Plan "Feature organisation".

### Upcoming decisions (not decided yet; each needs approval only if it leaves the Plan)
- **26 (Phase 7), Within Plan:** dispatcher, per-corporation claiming, leases and backoff (Plan 9, BL-92..BL-101); worker smoke test only; no new package expected (`HttpClient` is in the framework).
- **27 (Phase 8), Within Plan:** README content (list in CLAUDE.md "Deliverables"), `/simplify` once; scope cuts only in the Plan's order and logged.
- **28 (Open, needs the user):** OP-01, the receipt date of the task and therefore the 7-day deadline.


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
| 2026-12-13 | 13 | 13:25:33 | 13:31:53 | Implementation (Phase 2) | 7 | EF Core schema, migration with trigger and seed, Testcontainers fixture, 22 integration tests, verify-phase 2 with both agents, docs. |
| 2026-12-13 | 14 | 13:36:59 | 13:39:22 | Refactor (one type per file) | 3 | File split, convention in CLAUDE.md/rules/agent, script check with planted violations, build, tests, verify-phase 2, docs. |
| 2026-12-13 | 15 | 13:48:38 | 13:50:15 | Refactor (aggregate encapsulation) | 2 | Mutation tests first, aggregate fix, rules/agent/skills, both reviewers, docs. |
| 2026-12-13 | 16 | 13:55:37 | 14:02:46 | Implementation (Phase 3) | 8 | API foundation, compose, 27 integration tests, manual compose and port-conflict checks, verify-phase 3, docs. |
| 2026-12-13 | 17 | 14:06:41 | 14:09:12 | Phase 3 follow-up | 3 | Enum converter (test first), docs, manual verification record, verify-phase 3 again. |
| 2026-12-13 | 18 | 14:18:35 | 14:31:19 | Implementation (Phase 4) | 13 | Intake: parser, handlers, repository, controller, OpenAPI operations, 100+ tests, code review, verify-phase 4, docs. |
| 2026-12-13 | 19 | 14:53:14 | 14:55:09 | Handoff | 2 | Skill, measurements, reconciliation, `docs/handoff.md`. |
| 2026-12-13 | 20 | 14:59:15 | 15:00:55 | Decisions + plan | 2 | Approvals, outbox plan change, generic handoff, docs. |
| 2026-12-13 | 21 | 15:08:05 | 15:08:43 | Handoff | 1 | Measurements, reconciliation, `docs/handoff.md`. |
| 2026-12-13 | 22 | 15:20:59 | 15:35:37 | Implementation (Phase 5) | 15 | Outbox migration and writes, documents/transitions/history, preconditions, 57 tests, advisory-lock fix, verify-phase 5 with both agents, code review, docs. |
| 2026-12-13 | 23 | 15:53:10 | 15:59:03 | Phase 5 follow-up | 6 | Decision records rewrite, strict body-limit order with tests, advisory lock hardening and tests, snapshot alignment, manual compose re-run, verify-phase 5 with both agents, docs. |
| 2026-12-13 | 24 | 16:00:45 | 16:01:53 | Handoff | 2 | Measurements, reconciliation, `docs/handoff.md`. |

| 2026-12-13 | 25 | 16:04:35 | 16:10:05 | Implementation (Phase 6) | 6 | List endpoint, parser, cursor, repository, 53 tests, mutation check, verify-phase 6 started, docs. |
| 2026-12-13 | 26 | 16:13:53 | 16:18:31 | Phase 6 follow-up | 5 | Empty and repeated query parameters rejected (parser gate, raw query in the controller, `[DocumentedQueryParameter]`), 16 unit and 16 integration tests, BL-83, GP-13, decision 23e, verify-phase 6 with both agents. |
| 2026-12-13 | 27 | 16:23:14 | 16:25:01 | Workflow fix (final-state rule) | 2 | Rule file, skill links, fingerprint script, AI mistake 24, decision 24, final checks. |
| 2026-12-13 | 28 | 16:27:07 | 16:31:10 | Restructure (decision 25) | 5 | Application sub-folders, Api Contracts, namespaces and usings, rules, CLAUDE.md, Plan, final checks and verify-phase under the final-state rule. |

**Total so far: 1h 57m of 8h 00m** (14m unmeasured baseline + measured)

## Manual verification

Rules the user approved for manual verification instead of an automated test (`/verify-phase` and `bl-verifier` accept the record below as evidence; repeat the check when the covered code changes).

| Rule | Approved | Why manual |
|---|---|---|
| NFR-04 `docker compose up` starts API + DB + seed with no manual step; NFR-17 no fixed host ports | 2026-12-13 (Prompt 17) | An automated test would need Docker-in-Docker or a second compose project; the check is a one-off wiring check. |

**NFR-04 / NFR-17, run 2026-12-13 (Phase 3, macOS, Docker 29.2.1)**

| Step | Command | Actual result |
|---|---|---|
| Start | `docker compose up -d --build` | db, webhook-receiver and api containers started; the api waited for the db healthcheck (`Healthy`) |
| Port | `docker compose port api 8080` | `0.0.0.0:8080` |
| Health | `curl -i http://localhost:8080/health` | `200 OK`, body `Healthy`, header `X-Correlation-Id` set |
| No key | `curl -i http://localhost:8080/api/x -H 'X-Correlation-Id: demo-1'` | `401`, `application/problem+json`, `WWW-Authenticate: ApiKey`, body `{"title":"Unauthorized","status":401,"detail":"A valid X-Api-Key header is required.","traceId":"demo-1","code":"unauthorized"}` |
| OpenAPI | `curl http://localhost:8080/openapi/v1.json` | `200`, document with title "Damage Assessment Intake API" |
| Seed | `docker compose exec -T db psql -U damage -d damage_assessment -tc "select name, left(api_key_hash,8), webhook_url from corporations"` | `A | 20c4ba47 | http://webhook-receiver:8080/hooks/corporation-a` and `B | 06b6bc85 | http://webhook-receiver:8080/hooks/corporation-b` |
| Logs | `docker compose logs api` after a call with `X-Correlation-Id: demo-77` | JSON line for "ApiKey was challenged" contains `"CorrelationId":"demo-77"` in `Scopes` |
| Port conflict | `python3 -m http.server 8080 &` then `docker compose up -d --build --scale api=2` | api-1 on `8081`, api-2 on `8082` (8080 was taken); `curl` to both `/health` returned `200`; no exception or failure in the api logs (two instances migrated concurrently) |
| Clean up | `docker compose down -v` | containers, network and volume removed |

**Re-run after the enum converter change (Prompt 17, same day):** `docker compose up -d --build` then `docker compose port api 8080` gave `0.0.0.0:8084` (Docker took the next free port of the range); `/health` 200; no-key call with `X-Correlation-Id: rerun-1` gave 401 with `traceId":"rerun-1"`, `code":"unauthorized"`; `/openapi/v1.json` 200; `select count(*) from corporations` gave 2. The logs contain exactly one `Error` line on a fresh database: EF's own `Failed executing DbCommand ... SELECT ... FROM "__EFMigrationsHistory"`, which is the expected probe before the history table exists (it does not appear again on a database that is already migrated). Mention it in the README so it is not mistaken for a failure.

**NFR-04 / NFR-17 re-run after the advisory lock (Phase 5 follow-up, 2026-12-13, Prompt 23; separate project name `dacheck`, so the main volume was untouched)**

| Step | Command | Actual result |
|---|---|---|
| Start, two instances at once, empty DB | `docker compose -p dacheck up -d --build --scale api=2` | db healthy, then api-1 and api-2 started; host ports `8080` and `8081` |
| Health | `curl http://localhost:8080/health`, `:8081/health` | `200` and `200` |
| Migrations | `psql ... select count(*) from "__EFMigrationsHistory"`; `select to_regclass('outbox_events')` | `2` rows; `outbox_events` exists |
| Lock released | `psql ... select count(*) from pg_locks where locktype='advisory'` | `0` |
| Logs | `docker compose -p dacheck logs api`, grep `exception\|fail\|already exists` | one line: the known harmless EF `Failed executing DbCommand` probe of `__EFMigrationsHistory` on an empty database; no migration error |
| Authenticated 404 | `curl -i .../api/assessment-requests/<random id>/history -H 'X-Api-Key: dev-key-corporation-a'` | `404` |
| Clean up | `docker compose -p dacheck down -v` | containers, network and the `dacheck` volume removed |

## Scope cuts

None yet (after Phase 5). Deferred, not cut: `outbox_events` table moves from Phase 2 to Phase 5 (decisions 14k and 20; delivery stays in Phase 7). Record every deliberate cut here, with the reason (feeds the README).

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
10. **Generated migration was incomplete (Phase 2).** EF skips get-only properties unless configured, so the first migration lacked `incident_date` and `is_emergency` and gave the history `version` an identity column. Caught by reading the generated migration before using it; mapping fixed and the migration regenerated.
11. **Package version mismatch.** The AI pinned `Microsoft.EntityFrameworkCore.Design` 10.0.16 while the Npgsql provider uses EF 10.0.15, breaking the build (CS1705); aligned to 10.0.15.
12. **Expected exception type was wrong.** The AI's concurrency test expected `DbUpdateConcurrencyException`; the real database showed the loser can also fail on the history primary key. The test, the Plan (decision 2) and the Phase 5 notes now say both map to 412.
13. **Placeholder left in the log (Phase 2).** The AI left the text `VERDICT8` in a log row; the architecture reviewer caught it and it was replaced with the real verdicts.
15. **Order id with NUL or a lone surrogate gave a 500 (Phase 4).** The parser only checked the length of `externalOrderId`; text PostgreSQL cannot store reached Npgsql and failed there. Found by the built-in `/code-review`, not by my tests, which only used printable ids. Fixed test-first: control characters and invalid Unicode are field errors for every string field.
16. **Form-encoded body was swallowed (Phase 4).** All integration tests posted `application/json`; a manual `curl -d` (form content type) returned `invalid_json` because MVC's default form value provider consumed the body before the action read it. Caught by the manual compose smoke test. Fixed by limiting the value providers to route and query, with a test for other content types.
17. **Shared fake clock moved forward for every test (Phase 4).** My incident-date test advanced the shared `FakeTimeProvider`; it cannot go back, so the cleanup threw and later tests failed with 400. Caught by the first test run; the test now uses its own host.
18. **Plan edit landed in the wrong row (Phase 4 follow-up).** A scripted edit meant to add the create-operation OpenAPI task to Phase 4 searched for the next `| 0:` budget cell, skipped the `| 1:00 |` of Phase 4 and put the text in Phase 5. Caught while writing the handoff by reading the rows back; moved to Phase 4.
19. **Event persistence was planned too late (Plan, found after Phase 4).** The AI's Plan put the outbox row (BL-90/BL-91: stored in the same transaction as the change) into Phase 7 with delivery, so the committed intake endpoint stores no event and the guarantee cannot be added later without retrofitting. Neither reviewer flagged it because BL-90/91 were tagged Phase 7. Caught by the user asking where event persistence is; the Plan now builds it with the change that produces it (Phase 5).
14. **Aggregate leaked its mutable collections (Phase 1, found after Phase 2).** The AI exposed `List<T>` fields as `IReadOnlyList<T>`, which only hides mutation at compile time; a cast to `List<T>` or `IList<T>` bypasses version, history and the document limit. Found by the user reading the code. Both reviewers and the tests missed it because the tests only used the public API as intended, the checklists asked for layers, packages and rule coverage but never "what can a caller do with each returned object", and the architecture script cannot see it. Fixed with `AsReadOnly()`, mutation tests, and a read-the-code encapsulation check in `arch-reviewer`, `verify-phase` and the architecture rules.
20. **Plan claim about the EF migration lock was wrong a second time (Phase 5).** Phase 2 "verified" the built-in lock with a single migration; the same test failed as soon as `AddOutbox` was the second migration (`relation "outbox_events" already exists`). Caught by the existing concurrent-migration test, not by reasoning. Fixed with an advisory lock; the first version then deadlocked every round because a pooled connection keeps its session and the lock (found by the 30 s command timeout, fixed with an explicit unlock).
21. **Event enumeration crashed (Phase 5).** The first repository version added outbox events while still enumerating the change tracker (`Collection was modified`), a 500 on every create. Caught by the first test run; the list is materialised first.
22. **Fix before test (Phase 5).** After the code review found that an empty `If-Match` gave 412, the AI changed the controller before writing the test and its first test edit silently did not apply (the count of tests did not change). Noticed from the unchanged test count; the test now exists and passes.
23. **Body read before the preconditions (Phase 5).** The AI read the 64 KiB body in the controller before calling the handler and then proposed to document that as an exception to the PDF order of checks (BL-89 `[ASSUMED]`) instead of keeping the order. Caught by the built-in `/code-review`; the user chose the strict order, and the handlers now read the body through a delegate after 404, 428, 412.
24. **Verdict reported for code that changed after the last test run (Phase 6 follow-up, caught by the user).** After `bl-verifier` and `arch-reviewer` returned PASS, the AI applied a reviewer's NIT (`.ToList()` to `.ToList().AsReadOnly()` in `ListAssessmentRequestsHandler`), ran only `dotnet build`, and reported the phase as verified with a summary that said the tests had not been rerun. The full test run came afterwards, in a later command, and passed (199 unit, 258 integration), so the final code happened to be green, but the workflow was broken: a verdict was given for code that no test run had covered, and the reviewers had read the code before the edit. Cause: no rule said that a reviewer fix is a code edit that restarts the build and test step, and nothing could show it. Fix: one rule file, `.claude/skills/verify-phase/final-state-rule.md`, linked from both skills and `CLAUDE.md`, plus `scripts/code-fingerprint.sh` (a hash of every code file; equal before the test run and before the verdict means nothing changed in between). Decision 24 below. For the README AI-usage section.

## Git commit history

Repository initialized 2026-12-13 on branch `main`. The hash of a commit is recorded in the log by the *next* commit (a commit cannot contain its own hash).

| Date | Commit | Message |
|---|---|---|
| 2026-12-13 | c2d6ceb | chore: initialize project documentation and development workflow |
| 2026-12-13 | 7f9093f | docs: add plan, business logic and requirements; approve amendments |
| 2026-12-13 | dd8a5a8 | Add Claude Code skills, agents, rules and development workflows |
| 2026-12-13 | 8bd3007 | feat: scaffold solution, projects and architecture tests (Phase 0) |
| 2026-12-13 | bb3d272 | feat: add routing, lifecycle and document handling to the domain (Phase 1) |
| 2026-12-13 | bfdf748 | feat: add persistence, migrations and integration tests (Phase 2) |
| 2026-12-13 | a750c12 | feat: add API foundation, authentication and Docker Compose (Phase 3) |
| 2026-12-13 | 604b7aa | feat: add assessment intake, validation and idempotency (Phase 4) |
| 2026-12-13 | a778345 | chore: add handoff skill and finalize Phase 4 decisions |
| 2026-12-13 | 2e37f17 | feat: add lifecycle endpoints and transactional outbox writes (Phase 5) |
