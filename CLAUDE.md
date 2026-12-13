# DamageAssessment

Multi-tenant ASP.NET Core service that accepts damage-assessment requests from insurers (corporations), validates them, routes each one, tracks its lifecycle, and never creates the same order twice, even under concurrent load and multiple API instances.

Source of truth: `Technical Task Damage Assessment Intake Service.pdf` (repo root; kept locally and **excluded from Git** via `.gitignore`, so never `git add -f` it). It is a take-home task followed by a live technical interview, so every line must be explainable and changeable by the author. If this file and the PDF disagree, the PDF wins; flag it.

## Status

**Pre-implementation.** Only Claude Code config and docs exist. No .NET solution yet. Update this section as the structure changes.

## Working rules for Claude

- Prefer a smaller, correct, well-reasoned solution over a broad, fragile one. If scope is cut, cut it deliberately and record it in `docs/development-log.md` (it feeds the README "what I left out").
- Time-box of about 6-8 hours of work. Do not gold-plate.
- Ask before taking a decision that is not in the PDF and is hard to reverse (library choice, DB engine, schema shape, error codes). Once approved, record it under "Decisions" in the development log and, if it affects day-to-day work, in this file.
- Git is initialized (branch `main`). **Never commit or push without the user's explicit approval.** After each step: summarize the changes, show `git status`/diff summary, and suggest a meaningful commit message (imperative, scoped, explains why); wait for approval. After an approved commit, add it (hash, message, date) to the Git history table in `docs/development-log.md`.
- Work step by step: one small step at a time, verify it (build/test/run, or re-read the file for docs), and report the result before moving on.
- **Ask for approval before any major architectural decision or breaking change** (DB engine, ORM, project structure, public API shape, schema changes that alter existing migrations, dependency swaps). Present options with a recommendation and wait.
- **Time limit: 8 hours total** across all sessions (planning, implementation, testing, documentation). Track **measured** time, never estimates and never file timestamps: run `date` as the first command of every working turn and again as the last, then add a row (start, end, category, minutes) to the "Time tracking" table in `docs/development-log.md` and update the running total. Idle gaps between turns are not counted. Any time that was not measured must be labelled as such, never silently included. Tell the user when total reaches 7h (approaching limit), and **stop work at 8h**, summarizing what is done and what is cut.
- Do not initialize the .NET solution or start implementation until the user says so.
- Keep `docs/development-log.md` updated throughout the project: every step, decision, scope cut, AI mistake, time entry and approved commit goes in as it happens, not at the end.
- Keep this file current: whenever a decision is approved or the project structure changes, update CLAUDE.md in the same change.
- **Prompt logging:** append each of the user's actual prompts, verbatim, to `docs/ai/prompts.md` (numbered, dated, never edited or summarized).
- **Development log:** after each meaningful step, update `docs/development-log.md` (progress, approved decisions, commit history).
- The README must say which AI tools were used and for what, and include one thing the AI got wrong and how it was caught. Record such incidents in the development log under "AI mistakes caught" as they happen.

## Tech stack and constraints

- C#, ASP.NET Core, .NET 8 or later (pin the SDK in `global.json` once chosen; name SDK and Docker in README).
- Real relational DB: SQL Server preferred, PostgreSQL acceptable. **No in-memory storage**, including in tests.
- Schema through **versioned migrations**, never by hand. Document how migrations run and what happens when several API instances start at once (e.g. advisory lock or dedicated migrator step).
- `docker compose up` must start API + database + seed data with no further manual steps. Seed includes a webhook URL per corporation (can point at a fake receiver in compose).
- Tests: NUnit preferred. Run with one command (`dotnet test`) against the real DB engine (Testcontainers or compose DB). Inject the clock; tests must not depend on today's date.
- OpenAPI document, health endpoint, structured logs with a correlation id per request.
- No frontend.
- Any libraries are fine, but each notable one needs a stated reason (record in the log).

## Domain rules (summary; the PDF is authoritative)

**Tenancy/auth**
- `X-Api-Key` header resolves the corporation. Missing/unknown key: `401`.
- Never expose another corporation's data: cross-tenant reads/changes are `404`, never `403`.
- `externalOrderId` is unique per corporation, not globally.
- Seed at least corporations A and B, each with its own key, both configured for DE, AU, US. Keys in seed/config are fine; README explains production storage and rotation.

**Intake** `POST /api/assessment-requests`
- Fields: `externalOrderId` (trimmed, 1-64), `countryCode` (configured for corp; exact upper case), `currency` (that country's currency, exact upper case: DE/EUR, AU/AUD, US/USD), `estimatedDamageAmount` (> 0, max 2 decimals), `damageType` (Water, Fire, Storm, Glass, Other; case-sensitive), `incidentDate` (`yyyy-MM-dd`, not in future UTC, not more than 3 years back; exactly 3 years ago is valid), `isEmergency` (optional, default false), `documents` (optional, max 20, each Invoice/CostEstimate/DamagePhoto/Other, case-sensitive, duplicates allowed).
- Return **all** failing fields in one `400`. Malformed JSON and wrong types use the same error format. Unknown fields ignored; `null` counts as missing.

**Routing** (first match wins)
1. `isEmergency` -> ExpertReview
2. amount >= threshold for corporation+country -> ExpertReview
3. damageType in corporation's always-expert list -> ExpertReview
4. DamagePhoto AND (Invoice or CostEstimate) -> AutomaticReview
5. else ManualReview, with `missingDocuments` (`DamagePhoto` first, then `InvoiceOrCostEstimate`); empty for other routes.
- Result carries `routingReason` (values defined by us, documented in README).
- Default thresholds: DE 10000, AU 12000, US 15000; corporation may override per country. Seed: A no override, always-expert `Fire`; B DE threshold 5000, always-expert `Fire`, `Storm`.
- Thresholds, overrides, countries/currencies, always-expert lists, corporations live in the **database**; changing them needs no code change or redeploy and affects new requests only.

**Idempotency/concurrency**
- Same `externalOrderId` + same corporation: equivalent data -> `200` with the original (same `id`, `createdAtUtc`, current ETag); different data -> `409`.
- Equivalence after normalisation: trimmed case-sensitive id; documents compared as a set (order/duplicates ignored); amounts numerically equal. Compare against the **originally submitted** data, not current state.
- Validation runs before the idempotency answer (a now-invalid resubmission gets `400`).
- N identical parallel requests: exactly one `201`, rest `200`, one row, also across multiple API instances (enforce in the DB, e.g. unique constraint; an in-process lock is not enough).

**Lifecycle**
- Start: `AwaitingDocuments` if route is ManualReview, else `Open`.
- AwaitingDocuments + docs, still missing -> AwaitingDocuments. AwaitingDocuments + docs, nothing missing -> Open and route becomes AutomaticReview (rules 1-3 are not re-evaluated; new `routingReason`).
- Open --Start--> InReview --Complete--> Completed. AwaitingDocuments/Open/InReview --Cancel--> Cancelled. Anything else: `409`.
- `POST /api/assessment-requests/{id}/documents` `{ "documents": [...] }`: same entry rules, max 20 total counting duplicates; in Open/InReview stored without changing route; in Completed/Cancelled `409`.
- `POST /api/assessment-requests/{id}/transitions` `{ "action": "Start|Complete|Cancel" }`; other action value `400`.
- Both return `200` with the updated request and new ETag.

**Optimistic concurrency**: changing calls need `If-Match` (ETag). Missing -> `428`, stale -> `412`. Two callers on the same version must never both succeed.

**Audit history**: every change appends an entry (time, trigger, status before/after, route before/after); creation is the first entry. `GET .../{id}/history` returns oldest first. Append-only. Trigger names defined by us.

**Reading**
- `GET /api/assessment-requests/{id}`: current status, route, documents, ETag.
- `GET /api/assessment-requests`: caller's requests, newest first, cursor-paginated; no skips or duplicates while new rows arrive (including same-timestamp rows, so use a stable tiebreaker). Filters: `status`, `route`, `countryCode`, `createdFrom` (inclusive), `createdTo` (exclusive), `pageSize` (default 50, max 100, larger = `400`), `cursor` (opaque). Response `{ "items": [], "nextCursor": null|"..." }`. Bad filter/cursor: `400`.

**Notifications (webhooks)**
- Creation and every status change produces an event (unique id, request id, type, time). Adding documents without status change: no event.
- Event is stored in the **same DB transaction** as the change (outbox). A background worker POSTs it to the corporation's webhook URL; body carries the event id.
- At-least-once. Non-2xx, timeout or connection error = failed attempt; retry with increasing delay; after 5 total failed attempts mark failed and keep. No webhook URL -> mark not applicable, no retry.
- No event lost on process stop between commit and delivery. A slow/unreachable webhook must not delay other corporations.
- README states whether per-request event ordering is guaranteed and what happens with two worker instances. A small fake receiver (compose or tests) demonstrates it.

**Errors and checks order**
- All errors are RFC 9457 problem details with a stable machine-readable error code plus message.
- Statuses: 201 created (with `Location`, `ETag`), 200, 400, 401, 404, 409, 412, 428.
- Intake order: 401, 400, then idempotency (201/200/409).
- Existing-request calls: 401, 404 (own corporation only), 428, 412, 400 invalid body, 409 status disallows.
- Success body: `id`, `externalOrderId`, `status`, `route`, `routingReason`, `missingDocuments`, `documents`, `createdAtUtc`, `updatedAtUtc`.

## Required test coverage (minimum)

Each route incl. one threshold boundary, a corporation override, an always-expert type; ManualReview with each missing-documents combination; multiple failing fields and `incidentDate` limits; repeated identical + conflicting resubmission; parallel identical requests (one 201, one row); tenant isolation (same id for two corps, cross-corp 404); lifecycle (late documents completing, forbidden transition, missing and stale If-Match); parallel transitions on one version (one wins); pagination under inserts; notifications (stored with change, delivered, retried after failure). README explains test levels chosen and what is knowingly untested.

## Development standards

- Layered/clean structure with small, focused classes; domain rules (routing, validation, lifecycle) are pure and unit-testable, with the clock injected (`TimeProvider`).
- Nullable reference types on; warnings as errors where practical; async all the way with `CancellationToken`.
- Use `decimal` for money. Never `double`.
- All time in UTC.
- No business logic in controllers/endpoints. No hard-coded thresholds, countries or corporation data in code.
- Concurrency guarantees come from the database (unique constraints, row version/ETag, `SKIP LOCKED`-style claiming for the outbox), not from in-process locks.
- Never log API keys or secrets. Every log line carries the correlation id.
- Small, focused commits with meaningful messages ("commit as you work; we read the history").
- Code and comments in English; comments explain why, not what.

## Deliverables

Git repo with source, tests, README, docker-compose, and this agent config plus `docs/`. README covers: build/test/run, SDK + Docker versions, design decisions and rejected alternatives, idempotency guarantee and its limits, migrations and multi-instance startup, error codes / `routingReason` values / audit trigger names, event ordering and worker behaviour, what was left out and production steps (key storage, observability, scaling the worker), tests rationale, AI usage (with one mistake caught).

## Repository layout (planned; update when it changes)

```
CLAUDE.md
.gitignore
Technical Task Damage Assessment Intake Service.pdf   # local only, git-ignored
docs/
  ai/prompts.md            # verbatim user prompts
  development-log.md       # progress, decisions, git history, AI mistakes
src/                       # (not yet created) API + domain + infrastructure
tests/                     # (not yet created)
docker-compose.yml         # (not yet created)
README.md                  # (not yet created)
```

## Commands

None yet. Add build/test/run commands here once the solution exists (`dotnet build`, `dotnet test`, `docker compose up`).
