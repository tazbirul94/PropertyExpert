# Requirements

Functional and non-functional requirements of DamageAssessment, extracted from `Technical Task Damage Assessment Intake Service.pdf` (local, source of truth). Business rules are in [business-logic.md](business-logic.md) (`BL-xx`); design and phases are in [Plan.md](Plan.md). Each requirement lists where it is covered: the business rule, and the Plan phase (P0-P8) that delivers it.

Tags: **[PDF]** stated in the task, **[USER]** added by the user in this conversation, **[APPROVED]** our interpretation of a gap in the task, confirmed by the user on 2026-12-13.

## 1. Functional requirements

| Id | Requirement | Source | Business rule | Plan |
|---|---|---|---|---|
| FR-01 | Multi-tenant: caller identified by `X-Api-Key`; 401 on missing/unknown key | PDF | BL-01, BL-02 | P3 |
| FR-02 | Tenant isolation; cross-tenant access is 404, never 403; `externalOrderId` unique per corporation | PDF | BL-03, BL-04 | P4 |
| FR-03 | Seed at least corporations A and B with own keys, configured for DE, AU, US | PDF | BL-05, BL-15 | P2 |
| FR-04 | `POST /api/assessment-requests` with the documented fields | PDF | §3.1 | P4 |
| FR-05 | Validation: all failing fields in one 400; malformed JSON and wrong types in the same format; unknown fields ignored; null = missing | PDF | BL-20..BL-22 | P4 |
| FR-06 | Routing rules 1-5 in order, `missingDocuments`, `routingReason` | PDF | BL-30..BL-34 | P1, P4 |
| FR-07 | Default thresholds, per-corporation override, always-expert types, all in DB; config change affects new requests only | PDF | BL-10..BL-17 | P2 |
| FR-08 | Idempotency: same id + equivalent data = 200, different = 409; equivalence normalisation; compare against original submission | PDF | BL-40..BL-44 | P4 |
| FR-09 | Exactly one 201 under concurrent identical requests, also across several API instances | PDF | BL-45 | P4 |
| FR-10 | Lifecycle states and the allowed transitions; others 409 | PDF | BL-50..BL-53 | P1, P5 |
| FR-11 | `POST .../documents` with 20-entry total limit, status rules, late-document completion to AutomaticReview | PDF | BL-60..BL-64 | P5 |
| FR-12 | `POST .../transitions` Start/Complete/Cancel; other action 400 | PDF | BL-65..BL-67 | P5 |
| FR-13 | Optimistic concurrency: ETag, `If-Match`, 428 / 412; parallel changes on one version cannot both succeed | PDF | BL-70..BL-72 | P5 |
| FR-14 | Audit history, append-only and enforced by the database, ordered by request version, `GET .../history` oldest first | PDF, APPROVED | BL-75..BL-79a | P2, P5 |
| FR-15 | `GET /api/assessment-requests/{id}` | PDF | BL-80 | P4 |
| FR-16 | `GET /api/assessment-requests`: filters, newest first, cursor pagination without skips or duplicates | PDF | BL-81..BL-83 | P6 |
| FR-17 | Events on create and each status change, stored in the same transaction | PDF | BL-90, BL-91 | P5 (storage), P7 |
| FR-18 | Background webhook delivery, at-least-once, retries with growing delay, 5 attempts then Failed, NotApplicable without URL | PDF | BL-92..BL-94 | P7 |
| FR-19 | No event lost on process stop; safe lease recovery; slow/unreachable webhook does not delay other corporations; only failed deliveries count as attempts | PDF, APPROVED | BL-93a, BL-95, BL-96, BL-100, BL-101 | P7 |
| FR-20 | Responses: status codes, bodies, headers, problem details with stable error codes, order of checks | PDF | §10, §10.1 (BL-86..BL-88) | P3, P4, P5 |
| FR-21 | Health endpoint | PDF | BL-06 | P3 |
| FR-22 | OpenAPI document that accurately describes manually parsed request bodies, headers, error responses and the API-key scheme; Swagger UI (`/swagger`, dev and local compose only) renders it and can send the API key (decision 27) | PDF, APPROVED | BL-06 | P3 |

## 2. Non-functional requirements

| Id | Requirement | Source | Plan |
|---|---|---|---|
| NFR-01 | C#, ASP.NET Core; target **.NET 10 / C# 14**, Web API with controllers | PDF (.NET 8+), USER | P0 |
| NFR-02 | Real relational DB, no in-memory storage; **PostgreSQL** with EF Core | PDF, USER | P2 |
| NFR-03 | Schema through versioned migrations, never by hand; README explains how migrations run and what happens when several instances start at once | PDF | P2, P8 |
| NFR-04 | `docker compose up` starts API and DB with seed data and no manual step; seed includes a webhook URL per corporation (may point at a fake receiver) | PDF | P3 |
| NFR-05 | Tests with NUnit; **Testcontainers** on the real DB engine; one command (`dotnet test`) | PDF, USER | P2 onwards |
| NFR-06 | Clock injected; tests never depend on today's date | PDF | P1, P2 |
| NFR-07 | Structured logs with a correlation id per request | PDF, USER | P3 |
| NFR-08 | No frontend | PDF | all |
| NFR-09 | Any libraries allowed, each notable one justified; fewer dependencies preferred | PDF, USER | P0, P8 |
| NFR-10 | Clean Architecture, feature-based organisation; `src/` Api, Application, Domain, Infrastructure; `tests/` UnitTests, IntegrationTests | USER | P0 |
| NFR-11 | SOLID, KISS, DRY, YAGNI; no unnecessary abstractions or packages | USER | all |
| NFR-12 | Correctness over breadth: a smaller solution that is correct and well reasoned; cuts are deliberate and written down | PDF | all |
| NFR-13 | Concurrency guarantees come from the database, not in-process locks | PDF | P4, P5, P7 |
| NFR-14 | API keys never logged; production storage and rotation described in the README (hashed keys in DB in this solution) | PDF, ASSUMED | P3, P8 |
| NFR-15 | Time budget: about 6-8 hours of work; hard limit 8 hours measured across sessions; warn at 7h, stop at 8h | PDF, USER | all |
| NFR-16 | Single-command run: build, test and run documented; SDK and Docker versions named | PDF | P8 |
| NFR-17 | Docker host-port conflicts handled: configurable API port range and PostgreSQL host port, no fixed host ports that can clash, Testcontainers on random ports, README troubleshooting | APPROVED | P3, P8 |
| NFR-18 | Multi-instance migration locking verified by a test (concurrent `MigrateAsync` on an empty database), not assumed | APPROVED | P2 |
| NFR-19 | Numeric and size limits fixed and documented (business-logic.md section 12) | APPROVED | P4 |
| NFR-20 | Development log and time table are internally consistent: chronological, minutes computed by the stated rule | USER | all |

## 3. Process and delivery requirements

| Id | Requirement | Source |
|---|---|---|
| PR-01 | Git repository with source, tests and README; commit as you work, history is read | PDF |
| PR-02 | Return within 7 days of receiving the task (see Open point OP-01 on the deadline) | PDF |
| PR-03 | README covers: build/test/run; main design decisions, rejected alternatives and why; idempotency guarantee under concurrency and where it ends; how migrations run and multi-instance start; error codes, `routingReason` values, audit trigger names; event ordering and worker behaviour with several instances; what was left out and what to do before production (key storage, observability, scaling the worker); why the chosen test levels and what is untested; AI tools used and for what, plus one thing the AI got wrong and how it was caught | PDF |
| PR-04 | Plan, prompts and agent instruction files are in the repository (`docs/Plan.md`, `docs/ai/prompts.md`, `CLAUDE.md`) | PDF |
| PR-05 | Every line must be explainable and changeable by the author (follow-up interview: walk one request from HTTP to DB; trade-offs and failure cases; live changes such as a new country, routing rule or lifecycle state) | PDF |
| PR-06 | The assignment PDF stays local and is excluded from Git | USER |
| PR-07 | Never commit or push without the user's approval; summarize each step and suggest a commit message; verify each step; approval before major architectural decisions or breaking changes | USER |
| PR-08 | Prompts logged verbatim in `docs/ai/prompts.md`; the AI's replies, reviewer reports and verification outputs verbatim in `docs/ai/responses.md` (from Prompt 32; earlier turns not preserved); progress, decisions, measured time and commit history in `docs/development-log.md` | USER |
| PR-09 | Do not start implementation until the user says so | USER |

## 4. Required test coverage (minimum)

Each item is an integration test against the real database unless marked (U) for a unit test; Plan phase in brackets.

| Id | Test | Phase |
|---|---|---|
| T-01 | Each route, incl. one threshold boundary (equal), one corporation override, one always-expert type (U + integration) | P1, P4 |
| T-02 | ManualReview with each combination of missing documents: photo only missing, invoice/estimate only missing, both (U + integration) | P1, P4 |
| T-03 | Validation: several failing fields in one response; `incidentDate` limits (today, 3 years ago, one day too old, tomorrow) (U + integration) | P4 |
| T-04 | Repeated identical request (200) and conflicting request with the same `externalOrderId` (409) | P4 |
| T-05 | Parallel identical requests: exactly one 201 and one stored row | P4 |
| T-06 | Tenant isolation: same `externalOrderId` for two corporations; cross-corporation read answers 404 | P4 |
| T-07 | Lifecycle: late documents that complete a request; a forbidden transition; missing `If-Match`; stale `If-Match` | P5 |
| T-08 | Two parallel transitions on the same version: exactly one succeeds | P5 |
| T-09 | Pagination: no item skipped or repeated while new requests arrive | P6 |
| T-10 | Notifications: event stored with its change and only with it (P5); delivered, retried after a failed delivery (P7) | P5, P7 |
| T-11 | Clock injected everywhere; no test reads the system date | P1 onwards |
| T-12 | Order of checks (401, 400, idempotency; 401, 404, 428, 412, 400, 409) [ours, from PDF "Order of checks"] | P4, P5 |

| T-13 | History cannot be updated or deleted (trigger) and is ordered by `version` even with equal timestamps | P2, P5 |
| T-14 | Eight concurrent `MigrateAsync` calls on an empty database succeed; one history row per migration; seed rows exactly once | P2 |
| T-15 | (Phase 3: security scheme, body schemas, problem shape; Phases 4-6: per-operation parts) OpenAPI contract: request-body schemas, required fields, enums, `If-Match`, `ETag`, error responses, security scheme, anonymous `/health` | P3 |
| T-16 | Outbox: failed attempts counted, lease expiry re-claims without consuming an attempt, stale lease result rejected, slow corporation does not delay another | P7 |
| T-17 | Amount edge cases: `4200.5`, `4200.50`, `4200.500` equal; `4200.505` fails; below 0.01 and above the maximum fail; body over 64 KiB is `413` | P4 |

Additional tests we add: 5 failed deliveries end as `Failed`; no webhook URL ends as `NotApplicable`; slow webhook does not block another corporation; two dispatcher instances do not double-deliver; cursor tampering is `400`; two API instances against one DB for T-05.

## 5. Cross-check results

Cross-checked on 2026-12-13 (first round, extended in 5.4) against the PDF (all 11 pages), [Plan.md](Plan.md), and the earlier rule summary in `CLAUDE.md`. Result: **every PDF requirement has an owner (a BL rule, an FR/NFR/PR id and a Plan phase); no PDF requirement is missing from the Plan.** The items below are inconsistencies, gaps and ambiguities found. Fix proposals marked **Plan fix** need the user's approval before `docs/Plan.md` changes.

### 5.1 Inconsistencies

| Id | Finding | Proposed resolution |
|---|---|---|
| IN-01 | **Deadline.** The PDF is dated Dec 7, 2026 and demands return within 7 days of receiving it. Today is Dec 13; the file arrived in the project folder on Dec 13 (receipt date unknown). The deadline may be Dec 14 or Dec 20. The plan budgets about 6h 25m of work. | User to confirm the real receipt date; tell Katrin early if the date is at risk (the PDF asks for that). |
| IN-02 | Plan decision 8 says history is append-only but only "no update/delete in code". The PDF says history is **never** updated or deleted. | Plan fix: add a cheap DB-level guard (a trigger rejecting UPDATE/DELETE on the history table, created in the migration), or state the gap in the README. Recommend the trigger (about 10 minutes). |
| IN-03 | Plan decision 13 lists the error code `documents_not_allowed` but no code for a total of more than 20 documents, an invalid transition `action`, bad filters in the list endpoint other than `invalid_filter`, or empty `documents`. | Use `validation_failed` for body problems (documents limit, invalid action, empty list) and `invalid_filter` for query problems; add to the list in the README. No Plan change needed beyond naming (BL-63, BL-65, BL-83). |
| IN-04 | Plan phase 3 puts the API-key handler on the whole API, but `/health` and `/openapi/v1.json` must be reachable without a corporation (compose health checks). The PDF does not exempt them. | Treat as assumption BL-06; add `AllowAnonymous` to those two endpoints. |
| IN-05 | The early `CLAUDE.md` duplicated the business rules and could drift from the PDF. | Done in this change: `CLAUDE.md` now points to `business-logic.md` and `requirements.md` and no longer repeats the rules. |
| IN-06 | The PDF says the idempotent `200` returns the request "as it is now". The Plan lists the same-id lookup as a "fast path" but is silent on the case where the config changed after the original request and the old route differs from what routing would now say. | Clarified in BL-43: the persisted route is returned, never recomputed. No Plan change needed. |

### 5.2 Gaps and ambiguities in the PDF (decisions needed or taken)

| Id | Topic | Our interpretation | Where |
|---|---|---|---|
| GP-01 | `If-Match` format (strong/weak, quoted, `*`, malformed) | Exactly the quoted version we emit; anything else is `412` | BL-72 |
| GP-02 | Documents total above 20: 400 or 409 | 400 (body validity precedes status check) | BL-63 |
| GP-03 | Currency check when the country is invalid | Skip the currency-matches-country check | BL-24 |
| GP-04 | Amount precision/format (`4200.500`, exponent, huge values) | Numeric scale <= 2 (trailing zeros ok); must fit `numeric(18,2)` | BL-25 |
| GP-05 | Filter validation details (`countryCode`, time formats, `pageSize < 1`) | See BL-83 | BL-83 |
| GP-06 | Webhook payload shape, HTTP headers, backoff schedule, timeout | Ours, listed in BL-98 | BL-98 |
| GP-07 | Concrete seed API keys and webhook URLs | To define in Phase 2 (for example `dev-key-corporation-a`); only hashes in the DB, plain dev keys in README and compose | P2 |
| GP-08 | Does adding documents that changes nothing but the list append history? | Yes, one entry (`DocumentsAdded`) | BL-78 |
| GP-09 | Whether a failed delivery attempt counts when the worker crashes mid-delivery | Plan is silent. Proposal: the attempt counter is incremented when the lease is taken, so a crash still consumes an attempt and the 5-attempt cap always terminates | P7 (**superseded by BL-93a**: only recorded failures count, a crash costs no attempt; poison events are a documented production limitation, decision 26) |
| GP-10 | Cursor tied to the filters it was created with | Not enforced (YAGNI); a cursor with different filters still gives a consistent keyset page | BL-82 |
| GP-11 | Clock skew between API instances affects `createdAtUtc` ordering and lease times | Accepted and documented; keyset ordering uses `(createdAtUtc, id)` with v7 ids as tiebreaker | Plan 10, P8 |
| GP-12 | Reading `createdFrom`/`createdTo` with no offset | Reject (`400`); an explicit `Z` or offset is required | BL-83 |
| GP-13 | Empty (`status=`) or repeated (`status=A&status=B`) query parameters | Reject (`400 invalid_filter`) for every supported parameter; all failures aggregated in one response (approved in Prompt 26) | BL-83 |

### 5.3 Items confirmed present in all three sources

Tenancy and 404 rule; all field validations including `incidentDate` boundary; routing order and boundary `>=`; override and always-expert in DB; idempotency equivalence and concurrency; lifecycle table; documents endpoint rules; ETag/If-Match; audit history; list and pagination; outbox, retries, 5 attempts, NotApplicable, worker isolation; problem details with stable codes; order of checks; test list; README checklist; AI-usage disclosure.

### 5.4 Resolution (2026-12-13, Prompt 7)

| Id | Outcome |
|---|---|
| IN-01 | Still open: the user decides the deadline conversation (not a technical item). |
| IN-02 | Approved: DB trigger on history (decision 8, T-13). |
| IN-03 | Approved: error codes as proposed, plus `payload_too_large` (BL-88). |
| IN-04 | Approved: `/health` and `/openapi/v1.json` anonymous (BL-06). |
| IN-05, IN-06 | Done / clarified earlier. |
| GP-01..GP-08, GP-10..GP-12 | Approved as written (tag [APPROVED] in business-logic.md). |
| GP-09 | **Changed by the user**: only failed deliveries count as attempts, not lease acquisitions (BL-93a); added lease token recovery (BL-100). |
| New: amounts | Trailing zeros accepted; numeric limits documented (BL-25, section 12). |
| New: audit ordering | By request version (BL-79). |

New findings of this round:

| Id | Finding | Resolution |
|---|---|---|
| IN-07 | Plan decision 11 called the EF Core migration lock an *advisory* lock. Checked against Microsoft's EF 9 breaking-changes page and Npgsql-related sources: EF takes an exclusive lock (for Npgsql described as a table lock), and **it is skipped when the caller wraps migration in its own transaction**. The "advisory lock" claim was wrong and unverified. | Plan decision 11 corrected; migrations never run in an explicit transaction; test T-14 verifies behaviour; fallback is our own `pg_advisory_lock`. |
| IN-08 | The Plan's phase table summed to 6h 05m while the text said 6h 25m. | Plan corrected; new total 6h 30m after the amendments. |
| IN-09 | `docs/development-log.md` had progress rows out of chronological order (initial commit listed after later work), a wrong end time for one turn (12:30 vs the measured 12:22), time rows whose end did not match the last measured `date`, and minutes rounded inconsistently. | Rebuilt; rule stated in the log: minutes = last minus first `date` of the turn, rounded up to whole minutes, minimum 1. |
| IN-10 | Compose with a fixed host port would break on a busy port and on `--scale api=2`. | Decision 14 (configurable range). |
| IN-11 | Manually parsed bodies are invisible to the OpenAPI generator. | Decision 13a (documentation records, transformer, contract test T-15). |

## 6. Open points for the user

- **OP-01** (open) Confirm the receipt date of the task (deadline, IN-01).
- ~~OP-02~~ closed: trigger approved. ~~OP-03~~ closed: assumptions approved.

- **OP-01** Confirm the receipt date of the task (deadline, IN-01).
- **OP-02** Approve the DB trigger guarding history immutability (IN-02), or accept the README disclosure only.
- **OP-03** Confirm the [ASSUMED] interpretations (GP-01..GP-12); otherwise they stand as written.
- ~~OP-04~~ closed (Prompt 23): strict order, BL-89 approved. ~~OP-05~~ closed (Prompt 23): advisory lock approved (log decision 22).

## 7. Coverage status at the end of Phase 8

Where each Phase 8 requirement is answered (README section names are headings in [../README.md](../README.md)). Everything else is covered by tests: see `scripts/bl-coverage.sh` and the rule-to-test tables in [ai/responses.md](ai/responses.md) (reviewer reports).

| Requirement | Answered in |
|---|---|
| NFR-03 migrations and several instances | README "Migrations and starting several instances" |
| NFR-09 libraries justified | README "Main design decisions" (packages row), [Plan.md](Plan.md) "Dependencies" |
| NFR-14 key handling and rotation | README "What was left out", production step 1 |
| NFR-16 build, test, run, versions | README "Prerequisites and versions", "Build, test, run" |
| NFR-17 no fixed host ports, troubleshooting | README "Build, test, run" (port range, `.env`, `docker compose port`) |
| GP-11 clock skew | README "What was left out" (known limits) |
| PDF README checklist: design decisions, idempotency and its limit, error codes / `routingReason` / triggers, ordering and worker with several instances, left out and production, tests rationale and untested, AI tools and one mistake | README sections of the same names |
| BL-97 README states ordering and two-worker behaviour | README "Notifications: ordering and the worker" |

Open: **OP-01** (receipt date of the task, so the 7-day deadline) is the only item that needs the user. The submission itself (a link or archive with `.git`, sent to the named contact) is the user's step.
