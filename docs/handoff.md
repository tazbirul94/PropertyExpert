# Handoff

Snapshot written by `/handoff` from commands run at the time; regenerate it, do not edit it by hand. Rules and design live in the documents linked at the end, not here.

## Snapshot

| | |
|---|---|
| Written | 2026-12-13 15:09 |
| Branch / HEAD | `main` / `a778345` chore: add handoff skill and finalize Phase 4 decisions (on top of `604b7aa`, Phase 4) |
| Remote | `origin` https://github.com/tazbirul94/PropertyExpert.git (nothing was pushed by Claude) |
| Working tree | only this turn's prompt log entry and log rows (`docs/ai/prompts.md`, `docs/development-log.md`, `docs/handoff.md`); everything before it is committed |
| Docker | running (needed for `dotnet test`: Testcontainers starts `postgres:17-alpine`) |

## Phase status

| Phase | State | Verification | Budget | Measured |
|---|---|---|---|---|
| 0 Scaffolding | committed `8bd3007` | PASS | 0:20 | 4 min |
| 1 Domain | committed `bb3d272` | PASS | 0:45 | 4 min |
| 2 Persistence | committed `bfdf748` | PASS | 0:50 | 7 min + 5 min refactors (one type per file, aggregate encapsulation) |
| 3 API foundation + compose | committed `a750c12` | PASS (NFR-04/17 manual, recorded in the log) | 0:45 | 11 min |
| 4 Intake | committed `604b7aa` (decisions finalised in `a778345`) | PASS (arch-reviewer, bl-verifier, built-in `/code-review`); **no outbox event is stored on create yet** (Plan now builds it in Phase 5) | 1:00 | 13 min |
| 5 Lifecycle **+ transactional outbox writes** | **not started** | | 1:15 (was 0:50) | |
| 6 Reading | not started | | 0:25 | |
| 7 Notifications (delivery only) | not started | | 0:40 (was 1:05) | |
| 8 README + wrap-up | not started | | 0:30 | |

Budgets total 6h 30m, unchanged by the move of the outbox writes.

## Verification now (run at the time of writing)

- `dotnet build DamageAssessment.slnx`: 0 warnings, 0 errors.
- `dotnet test`: 136 unit + 132 integration = **268 passed, 0 failed**.
- `scripts/check-architecture.sh`: OK.
- `scripts/bl-coverage.sh`: 75 rules, 58 cited by a test. Not cited, all for later phases: BL-67, BL-70 (Phase 5), BL-91 (Phase 5, the event-with-change guarantee), BL-81, BL-82, BL-83 (Phase 6), BL-92..BL-99, BL-100, BL-101 (Phase 7). BL-91 was un-tagged from an intake test on purpose: that test proves the history row, not an event.
- Outbox check: `grep -rni outbox src` finds one comment only. **No outbox table, entity or event write exists.**

## Decisions in force (recorded in the log, decision 20; committed in `a778345`)

- Approved: no `[Consumes]` on the create endpoint (order of checks); the OpenAPI body is documented as `application/json` only and a contract test asserts it.
- Approved: BL-28 (text the database cannot store is a `400` field error, never a `500`).
- Plan amended: Phase 5 builds the `AddOutbox` migration (complete table of Plan decision 9) and writes the event rows in the same `SaveChanges` for creation (retrofit of intake), status changes and a status-changing document addition; Phase 7 keeps delivery (dispatcher, worker, sender, leases, retries).
- `/handoff` is project-independent (reads commands and documents from `CLAUDE.md`).

## Pending decisions

1. **OP-01** (`docs/requirements.md` section 6): the receipt date of the task is unconfirmed, so the 7-day deadline is unknown (PDF dated 2026-12-07). Needs the user. No other approval is open: no `[ASSUMED]` or `awaiting` marker remains in the business rules, Plan or `CLAUDE.md`.

## Known issues and README notes

Already decided and for the README (details in the log: decisions 14, 17, 19, 20, "Manual verification", AI mistakes 1-19):

- Validation runs before the idempotency lookup (BL-44): a retry that no longer validates (country removed, incident date older than 3 years) gets `400`, not `200`.
- An unauthenticated request to an unknown route is `401`, not `404`; the create endpoint reads the body as JSON whatever the Content-Type.
- The first start on an empty database logs one EF `Error` line (probe of `__EFMigrationsHistory`). Harmless.
- Startup and migration log lines have no correlation id (they are not requests).
- `docker compose`: API port range `8080-8089`, DB on `127.0.0.1:5433`; `docker compose port api 8080` shows the port; no API healthcheck in compose.
- Production: keys hashed in the DB (rotation by SQL), roles must not have `TRUNCATE` (the history trigger does not cover it), `IDatabaseProbe` exists only because Api must not touch `DbContext`.

Risks and reminders for Phase 5 (from the log and the code):

- **Outbox writes** (new): one migration `AddOutbox`; events written by the same `SaveChanges` as the change, in the single place that stores (`AssessmentRequestRepository`); `HistoryEntry.StatusChanged` already marks the entries that need an event; replay (`200`) and failed changes must write no event; the test cleanup `ResetRequestsAsync` must also clear the table.
- Concurrency losers fail in two ways (`DbUpdateConcurrencyException` and a duplicate history key `(request_id, version)`, SQLSTATE 23505); both map to `412` (Plan decision 2).
- `ProblemExtensions.Problem` throws on unmapped `ErrorKind`; add the precondition kinds (428, 412).
- Order of checks: 401, 404, 428, 412, body validation 400, then 409. The aggregate checks the document limit before the status.
- Reuse `JsonBody.TryParseObject`, `BoundedBodyReader`, `RequestLimits`; share the document-entry parsing now private in `IntakeParser`.
- `If-Match` must equal the quoted version exactly; anything else is `412` (BL-72).
- Extend `OpenApiContractTests` with the documents and transitions operations (`If-Match`, `ETag`, 400/401/404/409/412/428).

## Time (measured, `docs/development-log.md` "Time tracking")

- Total so far: **1h 16m of 8h 00m**, of which 14 min were unmeasured baseline.
- Remaining planned budget: phases 5-8 = 2h 50m (1:15 + 0:25 + 0:40 + 0:30). Work so far has run well under budget.
- Rules: warn at 7h, stop at 8h.

## Next steps

1. When the user says "start Phase 5": run `/implement-phase 5`. It runs `/verify-phase 5` and the built-in `/code-review` (concurrency-critical), fixes findings, updates docs and the log, and waits for approval before committing.
2. First actions, test first: (a) `AddOutbox` migration and event writes on create (retrofit) with the atomicity tests of the Plan row, (b) `If-Match` handling and 428/412 on documents and transitions, (c) late-document completion and the forbidden-transition matrix over HTTP, (d) two parallel transitions on one version: exactly one wins and one event exists (T-08), (e) `GET .../history` oldest first by version (BL-75..BL-79a, T-13), (f) OpenAPI operations.
3. Then Phase 6 (reading), Phase 7 (delivery of the stored events), Phase 8 (README, `/simplify`).

## Corrections made by this handoff

- `docs/development-log.md` Git history table: added `a778345` (it listed commits up to `604b7aa`).

## Documentation map

See the table in [CLAUDE.md](../CLAUDE.md): [business-logic.md](business-logic.md) (BL rules), [requirements.md](requirements.md) (FR/NFR/T, open points), [Plan.md](Plan.md) (architecture, phases), [development-log.md](development-log.md) (decisions, time, mistakes, commits), [ai/prompts.md](ai/prompts.md) (prompts). Workflow: `/implement-phase <n>`, `/verify-phase <n>`, `/handoff` (`.claude/skills/`).

## Resume prompt

```text
Continue the DamageAssessment project (take-home task, 8h limit, about 1h 16m used). Read CLAUDE.md and docs/handoff.md first, then check `git status` and `git log --oneline -5` so you work from the real state. Phases 0-4 and the handoff skill are committed (HEAD a778345). Phase 5 now also includes the transactional outbox writes (decision 20 in the development log). Do not commit, push or start Phase 5 without my approval. When I say so, run /implement-phase 5.
```
