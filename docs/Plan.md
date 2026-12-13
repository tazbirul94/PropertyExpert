# DamageAssessment: implementation plan

## Context

Build the multi-tenant Damage Assessment Intake Service from `Technical Task Damage Assessment Intake Service.pdf` (local, git-ignored; `CLAUDE.md` holds the rule summary). Stack chosen by the user: .NET 10 / C# 14, ASP.NET Core Web API with controllers, EF Core, PostgreSQL, NUnit, Testcontainers, Docker Compose, OpenAPI, structured logging. Clean Architecture, feature-organized, simple (SOLID/KISS/DRY/YAGNI, no needless abstractions or packages).

Environment checked: .NET SDK 10.0.400 present, Docker CLI 29.2.1 present but **the Docker daemon is not running** (needed for Testcontainers and compose; start Docker Desktop before Phase 2). Machine is arm64 (PostgreSQL, as planned).

Time: 8h hard limit. Planning so far about 0h 25m. Phases below total about 6h 30m (amended 2026-12-13; the first version said 6h 25m but its own table summed to 6h 05m, an arithmetic error), leaving a buffer of roughly 50 minutes after planning and documentation time.

## Solution structure

```
DamageAssessment.slnx            global.json (SDK 10.0.x, rollForward latestFeature)
Directory.Build.props            net10.0, LangVersion 14, Nullable, ImplicitUsings, TreatWarningsAsErrors
Directory.Packages.props         central package versions
docker-compose.yml  Dockerfile  README.md  .dockerignore
src/
  DamageAssessment.Domain/           no package or project references
  DamageAssessment.Application/      -> Domain
  DamageAssessment.Infrastructure/   -> Application, Domain
  DamageAssessment.Api/              -> Application, Infrastructure (composition root only)
tests/
  DamageAssessment.UnitTests/        -> Domain, Application
  DamageAssessment.IntegrationTests/ -> Api (WebApplicationFactory), Infrastructure
```

### Dependency rules (enforced by project references, plus one architecture test)
- Domain depends on nothing (BCL only). No EF, no ASP.NET, no logging.
- Application depends on Domain and BCL only (`TimeProvider`, `Microsoft.Extensions.*.Abstractions` if needed). Defines the ports it needs; no EF Core.
- Infrastructure implements Application ports with EF Core/Npgsql, outbox worker, webhook sender, migrations.
- Api references Application and Infrastructure only to wire DI. Controllers call Application handlers and never touch Infrastructure types or `DbContext`.
- Tests: UnitTests never touch DB or HTTP. IntegrationTests use the real PostgreSQL through HTTP.
- One cheap architecture test in UnitTests that reads project references/assembly references (no NetArchTest package).

### Feature organisation (same folder names across projects)
Features: `AssessmentRequests` (intake, documents, transitions, history, reading), `Corporations` (tenant config: API key, countries, thresholds, expert types, webhook URL), `Notifications` (outbox events, delivery). Shared cross-cutting code stays in `Common/` per project, kept small.

```
Domain/AssessmentRequests/   AssessmentRequest (aggregate), enums (Status, Route, DamageType, DocumentType, TransitionAction),
                             RoutingPolicy (pure), Lifecycle rules, HistoryEntry, MissingDocuments
Domain/Corporations/         RoutingConfiguration (value object: thresholds + expert types for one corp+country)
Domain/Notifications/        OutboxEvent (type, status, attempts, next attempt), delivery state rules
Application/AssessmentRequests/  one small handler class per use case, plain classes, no MediatR, grouped by responsibility
                                 (decision 25 of the log): Intake/ (CreateAssessmentRequest), Lifecycle/ (AddDocuments,
                                 Transition, change guard), Queries/ (GetAssessmentRequest, ListAssessmentRequests,
                                 GetHistory), Validation/ (hand parsers and their parsed results); the root keeps the shared
                                 IAssessmentRequestRepository port, errors and ETag
Application/Corporations/    ICorporationDirectory (resolve by key, read routing config) port
Application/Notifications/   IWebhookSender port, delivery orchestration (OutboxDispatcher)
Application/Common/          Result<T>/AppError (code, kind, message, field errors), ETag helpers
Infrastructure/Persistence/  AppDbContext, entity configurations per feature, Migrations/, seed data, repositories
Infrastructure/Notifications/ OutboxWorker (BackgroundService), HttpWebhookSender
Api/AssessmentRequests/      AssessmentRequestsController; Contracts/ (request-body documentation records + response records)
Api/Common/                  ApiKey auth handler, correlation-id middleware, ProblemDetails mapping, health, OpenAPI
```

## Key design decisions (need approval before building, see "Decisions to approve")

1. **Idempotency**: unique index on `(corporation_id, external_order_id)`. Intake does fast-path lookup, then INSERT; on unique violation (SQLSTATE 23505) re-read the winner and compare. Exactly one 201 even across API instances. Guarantee ends at: the key is the externalOrderId within one corporation; it does not dedupe differently spelled ids (case-sensitive by spec).
2. **Optimistic concurrency / ETag**: explicit `version int` column, EF concurrency token, incremented on every change. ETag is the quoted version, `"3"`. Alternative rejected: Postgres `xmin` (opaque, ties ETag to storage internals). **Finding in Phase 2:** when two writers change the same version, the loser's `SaveChanges` fails either with `DbUpdateConcurrencyException` (UPDATE version check) or with a unique violation on the history primary key (duplicate version), depending on which statement EF sends first; in both cases its transaction is rolled back and the winner's change stands. Phase 5 must map **both** to `412 precondition_failed`.
3. **Request parsing is manual, not model-bound**: the body is read as a `JsonDocument` and validated by an Application parser that collects all field errors (wrong types, `null` = missing, exact-case enums, 2-decimal amount, exact `yyyy-MM-dd`). Needed because (a) every failure must be one 400 in one format, and (b) existing-request calls must check 404 → 428 → 412 before body validity (400). FluentValidation rejected: extra package, and the rules are few.
4. **Errors**: handlers return `Result<T>` with an `AppError { Code, Kind, Message, Fields }`; one Api mapper turns Kind into RFC 9457 problem details (`application/problem+json`, `code` extension, `errors` list for 400, correlation id as `traceId`). No exceptions for expected flows.
5. **Tenant resolution**: `X-Api-Key` authentication handler hashes the key (SHA-256) and looks it up in `corporations.api_key_hash`; sets the corporation id claim. Every repository query is scoped by corporation id, so cross-tenant access naturally yields 404.
6. **Configuration in DB**: tables `countries (code, currency, default_expert_threshold)`, `corporations (id, name, api_key_hash, webhook_url)`, `corporation_countries (corporation_id, country_code, expert_threshold_override null)`, `corporation_expert_damage_types (corporation_id, damage_type)`. Read on every intake (no cache: YAGNI, and guarantees "new requests only"). The route is persisted on the request, so config changes never touch existing requests. Seed lives in a migration so `docker compose up` needs no extra step.
7. **Persistence of request**: columns for scalar fields; `documents` and `submitted_documents` as `text[]` (current list vs immutable original, for idempotent comparison against originally submitted data); enums stored as strings; `numeric(18,2)` amount; ids are `Guid.CreateVersion7()`; `created_at_utc`/`updated_at_utc` from `TimeProvider`. Numeric limits are fixed and documented in `docs/business-logic.md` section 12 (amount 0.01 to 9 999 999 999 999 999.99, trailing zeros accepted, scale at most 2; 64-char order id; 20 documents; pageSize 1-100; int32 version; 64 KiB request body).
8. **History + outbox in the same transaction**: every mutation adds one `assessment_request_history` row and (on create and status change only) one `outbox_events` row, all in a single `SaveChanges`. History rows carry `version` = the request's version after the change (creation = 1) with a unique index `(request_id, version)`; **history is ordered by `version`, never by time** (timestamps can tie or skew; time is shown but not used for ordering). Immutability is enforced by the database: the initial migration creates a `BEFORE UPDATE OR DELETE` trigger on `assessment_request_history` that raises an exception (approved 2026-12-13). Row triggers do not cover `TRUNCATE`; only the test cleanup helper truncates, and the README says production roles must not have TRUNCATE.
9. **Outbox worker** (amended and approved 2026-12-13):
   - **Split (2026-12-13, decision 20):** the table and the transactional event writes (creation, status changes) are built in Phase 5, together with the lifecycle changes that produce them; the delivery mechanism below (claiming, lease, retries, worker) is Phase 7.
   - `outbox_events`: `id, request_id, corporation_id, type, occurred_at_utc, sequence, status (Pending|Delivered|Failed|NotApplicable), failed_attempts, next_attempt_at_utc, lease_token, lease_until_utc, claim_count (diagnostic only), last_error`.
   - **Attempts count failures, not leases.** `failed_attempts` increases only when a delivery attempt ends as a failure (non-2xx, timeout, connection error) and that result is recorded. Taking a lease is not an attempt. At 5 failed attempts the status becomes `Failed` (kept). Backoff before the next try: 5 s, 30 s, 2 min, 10 min (configurable).
   - **Safe lease recovery.** Claiming runs in a short transaction: `SELECT ... WHERE status='Pending' AND next_attempt_at_utc <= @now AND (lease_until_utc IS NULL OR lease_until_utc < @now) ... FOR UPDATE SKIP LOCKED`, then sets a fresh `lease_token` (uuid) and `lease_until_utc = @now + 30 s` (longer than the 5 s delivery timeout plus a 5 s margin; `DeliveryPolicy.Validate()` rejects a configuration where it is not, at start, decision 26). Delivery happens outside the transaction. The result (Delivered / failed attempt / NotApplicable) is written with `WHERE id = @id AND lease_token = @token`; if zero rows match, the lease was lost to another worker and the result is discarded. A crash simply lets the lease expire; the event is claimed again and may be delivered twice (at-least-once, receivers dedupe on `eventId`). A crash does not consume an attempt, so a poison event that crashes the process every time would be retried forever; accepted and documented (visible through `claim_count`). All time comparisons use the injected `TimeProvider` value passed as `@now` (testable); lease 30 s is far above any realistic clock skew between instances.
   - **Tenant-independent delivery.** The dispatcher finds corporations with due events and claims per corporation (**refined in Phase 7, decision 26:** one event per delivery slot, taken after the global slot, so a lease never runs down while queued; no global head-of-line `ORDER BY`), then delivers with global parallelism 16 and a per-corporation cap of 2 concurrent deliveries (`SemaphoreSlim` per corporation), each attempt with a 5 s timeout. A slow or dead webhook can occupy only its own corporation's slots, and other corporations' events keep flowing. The webhook URL is read from the corporation row at delivery time; no URL means `NotApplicable`.
   - Payload: `eventId`, `requestId`, `type`, `occurredAtUtc`, `sequence` (request version after the change). **No ordering guarantee** between events of one request (documented); receivers use `sequence`. Several worker instances are safe (SKIP LOCKED, lease token).
10. **Pagination**: keyset on `(created_at_utc DESC, id DESC)` with v7 ids as the tiebreaker; cursor is base64url of `{ticks}.{id}`, validated (bad cursor → 400). Index `(corporation_id, created_at_utc DESC, id DESC)`. Known limit (README): a transaction that commits late with an earlier timestamp can appear on a page already passed.
11. **Migrations** (corrected 2026-12-13): EF Core migrations, applied at API startup with `Database.MigrateAsync()`, never inside an explicit transaction (EF 9+ skips its lock when the caller owns a transaction). EF Core 9+ takes a database lock before applying migrations. The first version of this plan called it an *advisory* lock; that was wrong: EF documents an "exclusive lock", and sources about the Npgsql provider describe a **table lock**, not `pg_advisory_lock`. **Verified in Phase 2:** `MigrationTests` runs 8 concurrent `MigrateAsync` calls on an empty database in 3 rounds per run (and repeatedly across runs): all succeed, one history row per migration, seed rows exactly once. The built-in lock was sufficient **while only one migration existed**. **Corrected in Phase 5 (2026-12-13):** with a second migration (`AddOutbox`) the same test failed (`42P07 relation "outbox_events" already exists`): an instance reads the applied migrations before it waits for EF's lock and then re-applies what the winner just finished. The fallback named here is now built: `DatabaseMigration.MigrateWithLockAsync` holds `pg_advisory_lock` on a separate connection around `MigrateAsync` (released explicitly, because a pooled connection keeps its session), and `MigrationTests` runs through it. Approved 2026-12-13 (Prompt 23): the lock connection is non-pooled so closing it always ends the session, the explicit unlock never masks a migration error, waiting is limited to 5 minutes; `MigrationLockTests` cover release after success and failure and a blocked waiter. Details: development log decision 22. Compose waits on a DB health check.
12. **Observability**: built-in `Microsoft.Extensions.Logging` with the JSON console formatter (structured), a correlation-id middleware (`X-Correlation-Id` in/out, logging scope, set on problem details). Serilog rejected (extra dependency, no need). Health: `/health` using a tiny custom check (`CanConnectAsync`), no extra package. OpenAPI: built-in `Microsoft.AspNetCore.OpenApi` served at `/openapi/v1.json`; no UI package until decision 27 added Swagger UI (static page over this document, `/swagger`, config-gated). `/health` and `/openapi/v1.json` are anonymous (approved); every `/api/**` endpoint requires the key.
13a. **OpenAPI for manually parsed bodies** (approved 2026-12-13): because bodies are parsed by hand (decision 3), the generator cannot see them. Documentation-only records in Api (`CreateAssessmentRequestBody`, `AddDocumentsBody`, `TransitionBody`; never used for binding) are attached to the operations by an `IOpenApiOperationTransformer` (`GetOrCreateSchemaAsync`), with `[Consumes("application/json")]`. **Phase 4 deviation (approved 2026-12-13, log decision 20):** no `[Consumes]` (a 415 would pre-empt the 404/428/412/400 order); a `[DocumentedRequestBody]` attribute plus the operation transformer attach the body instead, and MVC value providers are limited to route and query values. The document also describes: the `If-Match` header on the two change endpoints, `ETag`/`Location` response headers, problem-details responses (400, 401, 404, 409, 412, 413, 428) with the error `code`, the `X-Api-Key` security scheme, and enum values generated from the Domain enums (so allowed values cannot drift). A contract test fetches `/openapi/v1.json` and asserts request-body schemas, required fields, enums, headers, security scheme and anonymous `/health`.
14. **Docker port conflicts** (approved 2026-12-13): host ports are configurable and never fixed in a way that can clash. `docker-compose.yml` publishes the API as `"${API_PORT_RANGE:-8080-8089}:8080"` (Docker picks the first free port in the range, so a busy 8080 or `--scale api=2` both work) and PostgreSQL as `"127.0.0.1:${POSTGRES_HOST_PORT:-5433}:5432"` (default 5433 to avoid a local PostgreSQL on 5432). The webhook echo receiver is not published. Services talk over the compose network on fixed container ports, so host conflicts cannot break them. Testcontainers always uses random host ports. `.env.example` documents the variables; the README has a troubleshooting note ("port is already allocated": set the variable, or use `docker compose port api 8080` to find the port).
13. **Domain values to define (documented in README)**:
    - routingReason: `Emergency`, `AmountAtOrAboveThreshold`, `DamageTypeRequiresExpert`, `RequiredDocumentsPresent`, `RequiredDocumentsMissing`, `LateDocumentsCompleted`.
    - Audit triggers: `Created`, `DocumentsAdded`, `Started`, `Completed`, `Cancelled` (late-document completion is a `DocumentsAdded` entry whose status/route change shows it).
    - Event types: `AssessmentRequestCreated`, `AssessmentRequestStatusChanged`.
    - Error codes: `invalid_json`, `validation_failed`, `unauthorized`, `not_found`, `external_order_id_conflict`, `invalid_transition`, `documents_not_allowed`, `precondition_required`, `precondition_failed`, `invalid_filter`.

## Dependencies (each notable one justified)

| Package | Project | Why |
|---|---|---|
| Npgsql.EntityFrameworkCore.PostgreSQL | Infrastructure | EF Core provider for PostgreSQL |
| Microsoft.EntityFrameworkCore.Design | Infrastructure (PrivateAssets) | migrations tooling |
| Microsoft.Extensions.Logging.Abstractions | Application | `ILogger<OutboxDispatcher>` and source-generated `[LoggerMessage]` delivery logs (BL-102); Microsoft abstractions package, no provider; added in Phase 7 with the user's request for delivery logging (decision 26) |
| Microsoft.Extensions.DependencyInjection.Abstractions | Application | `IServiceCollection` for `AddApplication()` (Microsoft abstractions package, allowed by the dependency rules; added in Phase 0) |
| Microsoft.AspNetCore.OpenApi | Api | built-in OpenAPI document |
| Swashbuckle.AspNetCore.SwaggerUI | Api | interactive page at `/swagger` for manual testing (decision 27): static files only, no generator; on where `Swagger:Enabled` is true (Development, local compose), off by default |
| NUnit, NUnit3TestAdapter, Microsoft.NET.Test.Sdk | tests | required test framework |
| Testcontainers.PostgreSql | IntegrationTests | real PostgreSQL, one `dotnet test` command |
| Microsoft.AspNetCore.Mvc.Testing | IntegrationTests | in-process API via `WebApplicationFactory` |
| Microsoft.Extensions.TimeProvider.Testing | both test projects | `FakeTimeProvider` for the injected clock |

Deliberately NOT used: MediatR, AutoMapper, FluentValidation, Serilog, generic repository/UoW, mocking library (hand-written fakes and the real DB instead), FluentAssertions (NUnit constraints), Swashbuckle as the OpenAPI generator (`SwaggerGen`, `Annotations`, `Newtonsoft`): the built-in generator stays. **Swagger UI is allowed since decision 27 (2026-12-13, Prompt 31)** as `Swashbuckle.AspNetCore.SwaggerUI` only, a static page that renders the built-in document.

## Implementation phases (each ends with: build + tests green, summary, suggested commit message, your approval before commit)

| # | Phase | Scope | Budget |
|---|---|---|---|
| 0 | Scaffolding | Solution, 6 projects, props, central packages, `global.json`, empty DI extension methods, `.gitignore` additions, architecture test. Verify `dotnet build`. | 0:20 |
| 1 | Domain + unit tests | Enums, `RoutingPolicy` (5 rules, missing docs), `AssessmentRequest` aggregate (create, add documents, transitions, history entry creation), lifecycle rules. Unit tests: route table incl. threshold boundary (>=), override, always-expert, each missing-docs combination, all lifecycle transitions and forbidden ones, late documents. | 0:45 |
| 2 | Persistence + test fixture | `AppDbContext`, entity configs, initial migration with schema, history-immutability trigger and seed (corporations A/B with keys, countries, thresholds, expert types, webhook URLs), `MigrateAsync` at startup, Testcontainers `SetUpFixture` + `WebApplicationFactory` with `FakeTimeProvider`, table cleanup helper (truncates request/history/outbox only, never config). Needs Docker running. Verify migration applies and seed exists. **Concurrent-migration test (8 parallel `MigrateAsync`)** and history-trigger test. | 0:50 |
| 3 | Api foundation + compose | API-key auth handler (401), correlation-id middleware, problem-details mapper, `/health`, OpenAPI, Dockerfile, `docker-compose.yml` (postgres with healthcheck, api, echo-receiver image for webhooks). **Configurable ports (decision 14), OpenAPI request-body schemas and contract test (decision 13a).** Verify `docker compose up` (also with 8080 occupied), `/health`, 401 test. | 0:45 |
| 4 | Intake | Request parser/validator (all fields, all errors), `CreateAssessmentRequest`, routing with DB config, idempotency (201/200/409), `POST /api/assessment-requests` with Location + ETag, `GET /{id}`. Tests: validation matrix incl. incidentDate limits, malformed JSON/wrong types, repeat/conflict, equivalence normalisation, tenant isolation, 50 parallel identical requests across **two** factory instances against one DB (exactly one 201, one row). **OpenAPI (decision 13a):** attach the create operation (body reference, `ETag`/`Location`, 400/401/409/413 responses) and extend `OpenApiContractTests`. | 1:00 |
| 5 | Lifecycle | `POST .../documents`, `POST .../transitions`, `If-Match` (428/412) with the DB concurrency token, history rows, `GET .../history`, order of checks (401, 404, 428, 412, 400, 409). Tests: late documents completing, forbidden transition, 428/412, parallel transitions on the same version (exactly one wins), document limit 20 total. **Transactional outbox persistence (added 2026-12-13, decision 20; delivery stays in Phase 7):** new migration `AddOutbox` creates the complete `outbox_events` table of decision 9 (so Phase 7 needs no schema change); an `OutboxEvent` row (`AssessmentRequestCreated` / `AssessmentRequestStatusChanged`, `sequence` = request version) is written in the **same `SaveChanges`** as the change for creation (retrofit of the Phase 4 intake), for every status change (transitions) and for a document addition that changes status; none for a document addition without a status change (BL-90, BL-91); the test cleanup helper clears the table. Tests: an event exists exactly once per create and per status change and none for plain document additions; a change that fails (stale version, duplicate order id) leaves no event; two parallel transitions leave one event; an idempotent replay (200) creates no second event. **OpenAPI (decision 13a):** attach the documents and transitions operations (body references, `If-Match`, `ETag`, 400/401/404/409/412/428 responses) and extend `OpenApiContractTests`. | 1:15 |
| 6 | Reading | `GET /api/assessment-requests` with filters, `pageSize`, keyset cursor, `nextCursor`. Tests: filters, bounds (`createdFrom` inclusive/`createdTo` exclusive), pageSize>100 → 400, bad cursor → 400, no skip/duplicate while inserting concurrently, same-timestamp rows. **OpenAPI (decision 13a):** attach the list/get operations (query parameters, `nextCursor`, 400/401/404 responses) and finish the T-15 contract test. | 0:25 |
| 7 | Notifications | **Delivery only; the outbox rows are written in Phase 5 (decision 20).** `OutboxDispatcher` (called directly by tests, wrapped by `OutboxWorker`), `HttpWebhookSender`, backoff/attempt cap, not-applicable, lease reclaim. Tests with an in-test Kestrel receiver: events written in Phase 5 are delivered, retried after failure, failed after 5, no-URL not applicable, slow receiver does not block another corporation, two dispatchers do not double-deliver; the `outbox_events` table already exists from the Phase 5 `AddOutbox` migration; **attempts count failures only; an expired lease is re-claimed without consuming an attempt; a stale lease holder's result is rejected; a slow corporation with many events does not delay another**. | 0:40 |
| 8 | README + wrap-up | README per the task checklist (build/test/run, SDK/Docker versions, decisions + rejected alternatives, idempotency guarantee and limits, migrations, error codes/routingReason/triggers, event ordering and worker behaviour, left out + production steps, test rationale and untested areas, AI usage with one real mistake caught). Final review of `CLAUDE.md` and the dev log. **The README must list the production limitations recorded in decision 26 ("Production limitations for the README")**, and describe delivery as at-least-once, never exactly-once. | 0:30 |

Total about 6h 30m. If we run late, cut in this order and log each cut: (1) architecture test, (2) README polish, (3) parallel-instance test variants (keep one single-instance parallel test). Intake, concurrency, and outbox correctness are never cut.

## Testing strategy

- **Unit (UnitTests)**: pure Domain and Application logic: routing, lifecycle, parser/validator (given a fixed `FakeTimeProvider`), equivalence normalisation, cursor encode/decode. Fast, no I/O.
- **Integration (IntegrationTests)**: the real PostgreSQL via Testcontainers (one container per test run, shared through `SetUpFixture`), the full HTTP pipeline through `WebApplicationFactory`. Every behaviour listed under "Required test coverage" in `CLAUDE.md` is covered here, since correctness depends on DB constraints, transactions and HTTP semantics, not on mocks.
- **Time**: `TimeProvider` injected everywhere (`FakeTimeProvider` in tests); no test reads the system date.
- **Concurrency tests** use `Task.WhenAll` with a start barrier; assert on status counts and row counts in the DB.
- **Determinism for the worker**: tests call the dispatcher directly; the hosted worker is only smoke-tested.
- **Knowingly untested (to state in README)**: real network failure modes beyond timeout and refused connection, long-running load, process kill between commit and delivery (covered by design via lease, simulated by expiring a lease), compose end-to-end beyond a manual check.
- Single command: `dotnet test` (needs Docker running).

## Process rules (from `CLAUDE.md`)

Step by step, verify each step, suggest a commit message per phase, never commit or push without approval. Update `docs/development-log.md` (progress, decisions, measured time, commits) and `docs/ai/prompts.md` every turn; update `CLAUDE.md` (stack, layout, commands) as soon as the solution exists. Warn at 7h, stop at 8h.

## Decisions to approve

1. Version-column ETag (not `xmin`).
2. Manual JSON parsing with an all-errors collector (no model binding / FluentValidation).
3. Migrations applied at API startup using EF's built-in migration lock, verified by a concurrent-migration test (no separate migrator container).
4. Outbox claiming with `SKIP LOCKED` + lease; no per-request ordering guarantee, `sequence` field in the payload.
5. The compose fake webhook receiver is an existing echo image (no extra project); tests use an in-test Kestrel receiver.
6. Seed data (including API keys and webhook URLs) shipped inside a migration.
7. The names in item 13 (routingReason values, triggers, event types, error codes).

## Amendments approved 2026-12-13 (Prompt 7)

Approved: history immutability trigger; error codes (`validation_failed` for body problems, `invalid_filter` for query problems, `payload_too_large` for bodies over 64 KiB); anonymous `/health` and `/openapi/v1.json`; all [ASSUMED] business rules (now [APPROVED]); outbox counts failed deliveries only, lease token for safe recovery, per-corporation fairness (decision 9); trailing zeros accepted for amounts and numeric limits documented (decision 7); history ordered by request version (decision 8); Docker port handling (decision 14); OpenAPI for manual schemas (decision 13a); verified migration locking (decision 11).

## Verification (end of project)

1. `dotnet build` and `dotnet test` (Docker running): all green, no warnings.
2. `docker compose up --build` from a clean state: API healthy at `/health`, `/openapi/v1.json` served, seed present.
3. Manual smoke with `curl`: intake with key A (201), repeat (200), conflicting body (409), key B same `externalOrderId` (201), key A reading B's id (404), transition without `If-Match` (428), webhook visible in the echo receiver logs.
3a. With port 8080 occupied (for example `nc -l 8080`), `docker compose up` still starts and `docker compose port api 8080` shows the chosen host port.
4. Start two API containers (`docker compose up --scale api=2`) against one DB: both start without migration errors.
