# DamageAssessment

A multi-tenant ASP.NET Core service that accepts damage-assessment requests from insurers (corporations), validates them, routes each one, tracks its lifecycle, tells the insurer about changes through webhooks, and never creates the same order twice, even under concurrent load and with several API instances.

It is the take-home task *Damage Assessment Intake Service*. The task text itself is kept out of Git (`.gitignore`); its rules are written down with stable ids in [docs/business-logic.md](docs/business-logic.md) (`BL-xx`) and [docs/requirements.md](docs/requirements.md). Tests cite those ids.

## Contents

1. [Prerequisites and versions](#prerequisites-and-versions)
2. [Build, test, run](#build-test-run)
3. [The API in short](#the-api-in-short)
4. [Error codes, routingReason values, audit triggers](#error-codes-routingreason-values-audit-triggers)
5. [Main design decisions and rejected alternatives](#main-design-decisions-and-rejected-alternatives)
6. [Idempotency under concurrency, and where the guarantee ends](#idempotency-under-concurrency-and-where-the-guarantee-ends)
7. [Migrations and starting several instances](#migrations-and-starting-several-instances)
8. [Notifications: ordering and the worker](#notifications-ordering-and-the-worker)
9. [Tests: levels, rationale, what is not tested](#tests-levels-rationale-what-is-not-tested)
10. [What was left out, and what production needs](#what-was-left-out-and-what-production-needs)
11. [AI tools used](#ai-tools-used)
12. [Repository map](#repository-map)

## Prerequisites and versions

| Tool | Version used | Notes |
|---|---|---|
| .NET SDK | **10.0.100**, pinned in [global.json](global.json) (`rollForward: latestFeature`; built here with 10.0.400) | C# 14, nullable on, warnings are errors |
| Docker | **29.2.1** (macOS) with Compose v2 | needed for `docker compose up` and for `dotnet test` (Testcontainers) |
| PostgreSQL | **17** (`postgres:17-alpine`) | the task prefers SQL Server and accepts PostgreSQL |

## Build, test, run

```bash
dotnet build DamageAssessment.slnx        # 0 warnings expected
dotnet test DamageAssessment.slnx         # one command; Docker must be running (see "Tests")
docker compose up -d --build              # API + PostgreSQL + a fake webhook receiver, seed data included
docker compose port api 8080              # the host port Docker chose for the API
docker compose down -v                    # stop and delete the database volume
```

`docker compose up` needs no further step: the API applies the migrations, and the seed data (two corporations, countries, thresholds, webhook URLs) is part of the first migration.

**No fixed host ports can clash.** The API is published on the first free port of `8080-8089`; PostgreSQL on `127.0.0.1:5433`. Both can be changed with a `.env` file (copy [.env.example](.env.example)). If something already uses 8080, Docker simply picks 8081, and `docker compose port api 8080` shows which. Testcontainers uses random ports.

**Port troubleshooting.** `address already in use` for PostgreSQL: set `POSTGRES_HOST_PORT` in `.env` to a free port. The API is not reachable on 8080: run `docker compose port api 8080` (Docker took the next free port of the range), or widen `API_PORT_RANGE`. Tests never use these ports.

**Seed corporations** (only SHA-256 hashes of the keys are stored):

| Corporation | Id | API key | Threshold override | Always-expert damage types | Webhook URL |
|---|---|---|---|---|---|
| A | `a0000000-0000-0000-0000-00000000000a` | `dev-key-corporation-a` | none | Fire | `http://webhook-receiver:8080/hooks/corporation-a` |
| B | `b0000000-0000-0000-0000-00000000000b` | `dev-key-corporation-b` | DE = 5 000 | Fire, Storm | `http://webhook-receiver:8080/hooks/corporation-b` |

Both are configured for DE (EUR, default threshold 10 000), AU (AUD, 12 000) and US (USD, 15 000). The webhook receiver is an echo container; `docker compose logs webhook-receiver` shows what was delivered.

**Try it.** With the port from `docker compose port api 8080` (here 8080):

```bash
curl -i -X POST http://localhost:8080/api/assessment-requests \
  -H 'X-Api-Key: dev-key-corporation-a' -H 'Content-Type: application/json' \
  -d '{"externalOrderId":"ORD-2026-001","countryCode":"DE","currency":"EUR","estimatedDamageAmount":4200.50,
       "damageType":"Water","incidentDate":"2026-11-18","isEmergency":false,"documents":["CostEstimate","DamagePhoto"]}'
```

Interactive testing: **Swagger UI** at `http://localhost:<port>/swagger` (compose and `dotnet run` in Development only; use "Authorize" with an API key). The OpenAPI document at `/openapi/v1.json` is the built-in .NET one; Swagger UI only renders it (decision 27). `GET /health` checks the database. Both are anonymous; every `/api/**` endpoint needs the key.

**Logs** are one JSON object per line (built-in console formatter). Every request carries a correlation id: `X-Correlation-Id` is taken from the request or generated, returned in the response, put in every log scope and in the problem details `traceId`.

**Configuration** (environment variables use `__` for `:`):

| Key | Default | Meaning |
|---|---|---|
| `ConnectionStrings:DamageAssessment` | set by compose | the database |
| `Outbox:WorkerEnabled` | `true` | run the delivery worker inside this process |
| `Outbox:PollInterval`, `AttemptTimeout`, `LeaseDuration`, `Backoff`, `MaxFailedAttempts`, `PerCorporationConcurrency`, `GlobalConcurrency` | 1 s, 5 s, 30 s, 5 s / 30 s / 2 min / 10 min, 5, 2, 16 | the start fails if `LeaseDuration` is less than `AttemptTimeout` + 5 s, or any value is invalid |
| `Swagger:Enabled` | `false` (`true` in Development and in compose) | serve Swagger UI |

## The API in short

| Call | Success | Notes |
|---|---|---|
| `POST /api/assessment-requests` | `201` with `Location` and `ETag`; `200` for the same order with equivalent data; `409` for different data | body limit 64 KiB (`413`) |
| `GET /api/assessment-requests/{id}` | `200` with `ETag` | another corporation's id is `404` |
| `GET /api/assessment-requests` | `200 { items, nextCursor }` | filters `status`, `route`, `countryCode`, `createdFrom` (included), `createdTo` (excluded), `pageSize` (1-100, default 50), `cursor` |
| `POST /api/assessment-requests/{id}/documents` | `200` with the new `ETag` | needs `If-Match`; at most 20 entries in total |
| `POST /api/assessment-requests/{id}/transitions` | `200` with the new `ETag` | `{"action": "Start" \| "Complete" \| "Cancel"}`; needs `If-Match` |
| `GET /api/assessment-requests/{id}/history` | `200`, oldest first | by `version` |

Validation, routing, the lifecycle table, equivalence and the order of checks are specified rule by rule in [docs/business-logic.md](docs/business-logic.md). Order of checks: intake is `401`, `400`, then `201`/`200`/`409`; a call on an existing request is `401`, `404` (own corporation only), `428`, `412`, `413`, `400` for an invalid body, `409` for a status that does not allow the change (BL-89 places the body-size check there).

**One request, from HTTP to the database** (the path to walk through): `ApiKeyAuthenticationHandler` hashes `X-Api-Key` and finds the corporation, `AssessmentRequestsController` (thin) reads the bytes and calls `CreateAssessmentRequestHandler`; `IntakeParser` collects every field error; `RoutingPolicy` (pure) decides route and reason from the corporation's configuration read from the database; `AssessmentRequestRepository` inserts the request, its first history entry and its outbox event in **one** `SaveChanges`; the unique index on `(corporation_id, external_order_id)` decides who wins a race.

## Error codes, routingReason values, audit triggers

All errors are problem details (RFC 9457, `application/problem+json`) with a stable `code`, the correlation id as `traceId`, and for `400` an `errors` list of `{field, message}` with **every** failing field.

| `code` | Status | Meaning |
|---|---|---|
| `invalid_json` | 400 | the body is not parsable JSON or not a JSON object |
| `validation_failed` | 400 | one or more fields failed; `errors` lists all of them (wrong types too) |
| `invalid_filter` | 400 | a list filter, `pageSize` or `cursor` is invalid |
| `unauthorized` | 401 | missing or unknown `X-Api-Key` |
| `not_found` | 404 | unknown id, or another corporation's request |
| `external_order_id_conflict` | 409 | same `externalOrderId`, different data (names the id) |
| `invalid_transition` | 409 | action not allowed in the current status (names status and action) |
| `documents_not_allowed` | 409 | documents added to a `Completed` or `Cancelled` request |
| `precondition_failed` | 412 | `If-Match` does not equal the current `ETag` |
| `payload_too_large` | 413 | body over 64 KiB |
| `precondition_required` | 428 | `If-Match` missing or empty |
| `internal_error` | 500 | unexpected failure, never with internal details |
| `error` | any | any other framework status (for example 405) |

**`routingReason`** (the rule that decided the route): `Emergency` (rule 1), `AmountAtOrAboveThreshold` (2; equal routes to an expert), `DamageTypeRequiresExpert` (3), `RequiredDocumentsPresent` (4, `AutomaticReview`), `RequiredDocumentsMissing` (5, `ManualReview` with `missingDocuments`), `LateDocumentsCompleted` (late documents completed a `ManualReview` request; rules 1-3 are not evaluated again).

**Audit trigger names:** `Created`, `DocumentsAdded` (also when the addition completes a request: its before/after show the status and route change), `Started`, `Completed`, `Cancelled`. Each entry has `version`, time, trigger, status and route before and after. **Event types:** `AssessmentRequestCreated`, `AssessmentRequestStatusChanged`. `missingDocuments` values: `DamagePhoto`, `InvoiceOrCostEstimate`.

## Main design decisions and rejected alternatives

The full records, with options and reasoning, are in [docs/development-log.md](docs/development-log.md) (decisions 1-27) and [docs/Plan.md](docs/Plan.md). The ones that shape the code:

| Decision | Chosen | Rejected, and why |
|---|---|---|
| Architecture | Clean Architecture by feature: Domain (no references), Application, Infrastructure, Api (composition root); Application grouped by responsibility (`Intake`, `Lifecycle`, `Queries`, `Validation`) | MediatR, a generic repository/unit of work, AutoMapper: more indirection than a service this size needs |
| Request parsing | Read the body as JSON and validate by hand with an all-errors collector | Model binding with FluentValidation: model binding answers before the `404/428/412` checks and reports errors in its own format; the task needs one format and a fixed order of checks |
| Errors | `Result<T>` with an `AppError`; one place maps it to problem details | Exceptions for expected flows |
| Idempotency | unique index `(corporation_id, external_order_id)`, insert, on conflict re-read and compare | an in-process lock (fails with several instances); `SELECT` then `INSERT` without a constraint |
| ETag | an explicit integer `version` column used as a concurrency token; the ETag is `"3"` | PostgreSQL `xmin` (opaque, ties the API to storage internals) |
| Configuration | countries, thresholds, overrides, always-expert types and webhook URLs are rows in the database, read on every intake; the route is stored on the request | a cache (not needed, and it would blur "new requests only") |
| Audit history | append-only, ordered by request `version`, a database trigger rejects `UPDATE` and `DELETE` | ordering by time (timestamps tie and skew); a code-only guard |
| Events | an outbox row written in the same transaction as the change | publishing from the request thread (loses events on a crash) |
| Pagination | keyset on `(created_at_utc DESC, id DESC)`, cursor = base64url of `{ticks}.{id}` | offset paging (skips and repeats under inserts) |
| Tenant resolution | API key hashed with SHA-256 in the database; every repository query is scoped to the corporation | a global lookup with a post-check (would leak existence as `403`) |
| Time | `TimeProvider` injected everywhere; all times UTC | `DateTime.UtcNow` |
| OpenAPI | the built-in generator, extended with transformers because the bodies are parsed by hand; Swagger UI only as a viewer | Swashbuckle as the generator (a second generator that could disagree with the contract tests) |
| Packages | EF Core + Npgsql, NUnit, Testcontainers, `Microsoft.AspNetCore.Mvc.Testing`, `Microsoft.Extensions.*.Abstractions`, `Swashbuckle.AspNetCore.SwaggerUI` | Serilog (the built-in JSON console formatter is enough), mocking libraries and FluentAssertions (hand-written fakes and the real database instead) |

## Idempotency under concurrency, and where the guarantee ends

**How.** `externalOrderId` is unique per corporation by a unique index, not by code. Intake validates first, then looks the order up (fast path); if it is absent it inserts. When two or more requests race, the database lets exactly one insert succeed; the others get a unique violation (SQLSTATE `23505`), re-read the winner's row and compare. The answer is `201` for the winner, `200` for equivalent data and `409` for different data. This is decided by the database, so it holds across any number of API instances sharing the database. Tests fire 50 identical requests in parallel **across two API instances** on one database and assert exactly one `201` and one row; parallel requests with the same id but different data (one created, the rest `409`); and parallel identical requests from two corporations (one request each).

**Equivalence.** Compared against the data **originally submitted** (a separate immutable copy), after normalisation: `externalOrderId` trimmed and case-sensitive, `documents` as a set (order and duplicates ignored), amounts numerically (`4200.5` = `4200.50`), defaults applied. A request that later got documents or changed status still answers an identical resubmission with `200` and its current state.

**Where it ends.**
- The key is the trimmed, case-sensitive `externalOrderId` within one corporation. `ORD-1` and `ord-1` are different orders (the task says case-sensitive); the service does not guess they are the same.
- Validation runs before the lookup, so a resubmission that no longer validates (a country removed since) is `400`, not `200`.
- A client that gets no answer (timeout) can safely retry, but the guarantee covers the *order*, not side effects at the insurer; webhooks are at-least-once (below).
- `ETag`/`If-Match` protect changes, not intake: two *different* bodies with the same id racing is decided by whoever inserts first; the other gets `409`.

**Optimistic concurrency.** Every change increments `version` (a concurrency token). Two callers changing the same version: the loser fails either on the `UPDATE` version check or on the unique `(request_id, version)` of the history; both are mapped to `412`. A test runs parallel transitions on the same version and asserts exactly one success.

## Migrations and starting several instances

Schema changes are EF Core **versioned migrations** (`InitialCreate`: tables, the history trigger and the seed data; `AddOutbox`), never applied by hand. The API applies pending migrations at startup, **outside** any explicit transaction.

**Several instances starting at once.** EF's own migration lock was not enough: with two migrations, an instance read the applied list before waiting for the lock and then re-applied what the winner had just finished (`42P07 relation already exists`, reproduced by a test). So `DatabaseMigration.MigrateWithLockAsync` holds a PostgreSQL **advisory lock** (`pg_advisory_lock`) on a separate, non-pooled connection around `MigrateAsync`: one instance migrates while the others wait (at most 5 minutes), then find nothing to do. The lock connection is non-pooled so closing it always ends the session, and the explicit unlock never hides a migration error. A test runs eight concurrent migrations against an empty database (three rounds per run) and checks one history row per migration and the seed rows exactly once; further tests cover release of the lock after success and after failure and a blocked waiter.

Notes: production database roles must not have `TRUNCATE` (a row trigger does not cover it; the tests clean up with it); a failed migration stops that instance from starting; for large production changes a separate migrator step (job) is the usual next step.

## Notifications: ordering and the worker

- **Events.** Creating a request and every status change store one event in the same transaction as the change. Adding documents without a status change stores none (adding documents that move `AwaitingDocuments` to `Open` does). Payload: `eventId`, `requestId`, `type`, `occurredAtUtc`, `sequence` (the request version after the change).
- **Delivery guarantee: at-least-once, never exactly-once.** A non-2xx answer, a timeout (5 s) or a connection error is a failed attempt. Retries wait 5 s, 30 s, 2 min, 10 min; after 5 failed attempts the event is `Failed` and kept. A corporation without a webhook URL gets `NotApplicable`, not retried. A crash after the receiver answered but before the result is stored sends the event again. **Receivers must ignore duplicates by `eventId`** and order by `sequence`.
- **Do events for one request arrive in order? No guarantee (BL-97).** Events of different requests, and even of one request, may arrive out of order (a retry of an earlier event can land after a later one). `sequence` lets the receiver order them.
- **No event is lost** when the process stops between commit and delivery: the event is already in the database, and delivery starts from the database. Only failed deliveries count as attempts; claiming or an expired lease is not an attempt.
- **One slow or dead webhook does not delay others.** The worker serves each corporation with its own tasks, at most 2 concurrent deliveries per corporation (16 in total); a lease starts only when a send starts.
- **Two worker instances at once are safe.** A claim is `SELECT … FOR UPDATE SKIP LOCKED` in a short transaction that sets a lease token and an expiry (30 s); delivery happens outside it. A result is written only under the current lease token, so a late result from an expired lease changes zero rows and is discarded. If a worker dies, its lease expires and the event is claimed again. Concurrency comes from the database, not from process locks.
- **Observability.** Every outcome is a structured log line with ids and a short reason (`HTTP 503`, `timeout`, `connection error: …`) and never the URL or payload: delivered, no URL, retry scheduled (warning), permanently failed (error), lease recovered (warning), result discarded (warning). Background lines have no correlation id (no request); the event id correlates them.
- The worker runs **inside the API process** (`Outbox:WorkerEnabled`); see production notes.

## Tests: levels, rationale, what is not tested

`dotnet test DamageAssessment.slnx` runs everything with one command: **216 unit and 290 integration tests**. The integration tests start one `postgres:17-alpine` container per run (Testcontainers, random port) and run the real HTTP pipeline in process (`WebApplicationFactory`). There is no in-memory substitute for the database anywhere. The clock is injected (`FakeTimeProvider`); no test depends on today's date.

| Level | What | Why at this level |
|---|---|---|
| Unit | routing rules and boundary, aggregate lifecycle, document handling, equivalence, parsers (several failing fields, `incidentDate` limits), cursor, delivery policy and its validation, architecture rules (layers, forbidden packages) | pure logic is fast to test exhaustively |
| Integration | every endpoint; idempotency and parallel identical requests; tenant isolation; `If-Match` `428`/`412`; parallel transitions; keyset pagination while inserting; outbox written with the change; delivery, retries, `Failed` after 5, no-URL, slow corporation not blocking another, two dispatchers delivering once, lease recovery and stale results; migrations and the multi-instance lock; OpenAPI contract; Swagger UI | correctness here depends on constraints, transactions, HTTP semantics and the real database, which mocks cannot show |

Delivery tests call the dispatcher directly with a fake clock and a real receiver; the hosted worker has one smoke test. Rules not yet cited by a test are listed by `scripts/bl-coverage.sh`; BL-97 (ordering and two workers) is a README rule and is answered in "Notifications" above.

**Knowingly not tested:** network failure modes beyond timeout and refused connection; long-running load and throughput; killing the process between commit and delivery (covered by design and simulated by expiring a lease, not by killing a process); the compose end-to-end run (`docker compose up`, ports, seed, webhook delivery) was checked by hand and recorded in [docs/development-log.md](docs/development-log.md) ("Manual verification") because an automated test would need Docker-in-Docker; real clock skew between instances; Swagger UI in a real browser (its files and configuration are tested, the API calls it would send were made with `curl`).

## What was left out, and what production needs

Cut deliberately (the task prefers a smaller correct solution; nothing in the required scope was cut):

- No frontend, no authentication beyond the API key, no rate limiting, no separate migrator job, no caching of configuration, no metrics or tracing, no admin API for the configuration tables (they are changed in the database, as the task allows), no pagination total count.

Known limits, accepted for this task:

- **Keyset pagination** takes the timestamp in the application before commit. A transaction that commits late with an earlier timestamp can appear on a page already passed. A fix needs a commit-ordered sequence.
- **Clock skew** between API instances affects `createdAtUtc` ordering (the id breaks ties) and lease times (30 s is far above realistic skew; the start fails if the lease is not at least the attempt timeout + 5 s).
- Unauthenticated calls to an unknown route are `401`, not `404` (the fallback policy answers first). A body is read as JSON whatever its `Content-Type`.
- The first start on an empty database logs one harmless EF error line (probe of `__EFMigrationsHistory`); startup log lines have no correlation id.

Before production:

1. **API keys.** Seed keys in the migration are for development only. Production: generate high-entropy keys per corporation, store only a hash (as here; SHA-256 is acceptable for high-entropy keys, a slow hash is not needed), keep secrets in a secret store, allow **two active keys per corporation** so keys rotate without downtime (issue new, deploy, retire old), add expiry and last-used time, and never log keys (none are logged). Terminate TLS in front of the API.
2. **Webhooks.** Treat the webhook URL as untrusted: HTTPS only, allow-list or egress proxy against SSRF, sign payloads (HMAC with a per-corporation secret) so receivers can verify the sender. Today redirects are not followed but nothing else is filtered.
3. **Scaling the worker.** Run the worker as its own deployment from the same code (`Outbox:WorkerEnabled=false` on API instances) so a delivery backlog cannot starve requests; scale it by outbox age; consider `LISTEN/NOTIFY` instead of polling once latency matters. Per-corporation caps are per process (N workers allow 2N per corporation); the database guarantees *exactly one claim*, not the caps.
4. **Poison events and dead letters.** A crash costs no attempt, so an event that crashes the process on every send is retried forever (`claim_count` and the "lease recovered" warning are the signals). Add a claim cap that moves it to `Failed`, alert on `Failed` events, add a replay endpoint and retention for delivered rows. An expired but not yet re-claimed lease still accepts its holder's late result.
5. **Observability.** Metrics (outbox depth, age of the oldest pending event, failures per corporation, request latency), distributed tracing, alerts, log shipping with the correlation id. Today: structured logs and the health check.
6. **Operations.** A migrator step with its own role, backups, connection-pool and database sizing, read replicas for listing if needed, a retention policy for history and outbox.

## AI tools used

- **Claude Code** (Anthropic's CLI, Claude models) wrote most of the code, tests and documents, one small step at a time, test first, with every decision that was not in the task put to me for approval. I read, ran and own every line.
- **Project agent files** are in the repository: [CLAUDE.md](CLAUDE.md) (rules and context), `.claude/rules`, `.claude/skills` (`implement-phase`, `verify-phase`, `handoff`), `.claude/agents` (`bl-verifier`: do code and tests match the business rules; `arch-reviewer`: architecture and simplicity) and `scripts/` (build-independent checks: architecture rules, business-rule coverage, a code fingerprint, measured time, response logging).
- **Plan and prompts** are included: [docs/Plan.md](docs/Plan.md), every prompt verbatim in [docs/ai/prompts.md](docs/ai/prompts.md), and from Prompt 32 on the AI's replies, reviewer reports and verification output verbatim in [docs/ai/responses.md](docs/ai/responses.md) (earlier outputs were not kept and are not reconstructed). Progress, decisions, measured time, scope cuts and commits are in [docs/development-log.md](docs/development-log.md).
- **Built-in reviews**: two read-only reviewer agents after each phase, `/code-review` on the concurrency-critical phases and `/simplify` once at the end.

**One thing the AI got wrong, and how it was caught.** The AI wrote in the plan that EF Core 9+ already takes a PostgreSQL *advisory* lock, so several instances could start and migrate safely. I asked it to verify that claim. The documentation describes an exclusive (table) lock, not an advisory lock, and EF skips it when the caller wraps migration in a transaction. That concurrent-migration test passed with one migration, but failed once a second migration existed (`42P07 relation already exists`), which led to the advisory-lock design above. Many other mistakes (a verdict reported for code that changed after the last test run, caught by me; tests written after the code, caught by the workflow's own rule; an incomplete generated migration; a form-encoded body swallowed by MVC, caught by a manual `curl`; and more) are listed in the development log under "AI mistakes caught".

## Repository map

```
src/DamageAssessment.Domain          pure rules: aggregate, routing, lifecycle, enums (no references)
src/DamageAssessment.Application     handlers, parsers, ports, outbox dispatcher and policy
src/DamageAssessment.Infrastructure  EF Core mapping, migrations, repositories, outbox store, webhook sender
src/DamageAssessment.Api             controllers, authentication, problem details, OpenAPI, worker, Program.cs
tests/DamageAssessment.UnitTests     pure logic and architecture rules
tests/DamageAssessment.IntegrationTests  real PostgreSQL, HTTP pipeline, concurrency, delivery
docs/                                Plan, business rules, requirements, development log, AI prompts and responses
scripts/                             check-architecture, bl-coverage, code-fingerprint, turn-time, log-response
```

## Development timeline

![Window](https://img.shields.io/badge/window-5%20h%2057%20min-blue) ![Logged](https://img.shields.io/badge/logged%20Claude%20time-2h%2040m-brightgreen) ![Commits](https://img.shields.io/badge/commits-14-informational) ![Phases](https://img.shields.io/badge/phases-9%2F9-success) ![Tests](https://img.shields.io/badge/tests-506%20passing-success) ![Business rules](https://img.shields.io/badge/business%20rules-76%2F76%20tested-success)

| | |
|---|---|
| **Development window** | **5 h 57 min** wall-clock, 2026-12-13 11:59 (`c2d6ceb`) to 17:55; includes manual review, approvals, testing and idle time |
| **Logged Claude time** | **2h 40m** : measured working turns plus a 14 min labelled estimate ([log](docs/development-log.md#window-vs-logged-time))|
| **Commits** | **14**, latest `c138a3e` at 17:45 |
| **Phases** | **9 of 9** (0-8) implemented |
| **Tests** | **506** (216 unit, 290 integration on real PostgreSQL), 0 failing |
| **Business rules** | **76 of 76** cited by a test (`scripts/bl-coverage.sh`) |
