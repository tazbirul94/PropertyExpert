# Handoff

Snapshot written by `/handoff` from commands run at the time; regenerate it, do not edit it by hand. Rules and design live in the documents linked at the end, not here.

## Snapshot

| | |
|---|---|
| Written | 2026-12-13 16:02 |
| Branch / HEAD | `main` / `2e37f17` feat: add lifecycle endpoints and transactional outbox writes (Phase 5) |
| Remote | `origin` https://github.com/tazbirul94/PropertyExpert.git (nothing was pushed by Claude) |
| Working tree | only this turn's documentation edits (`CLAUDE.md`, `docs/development-log.md`, `docs/ai/prompts.md`, `docs/handoff.md`); all code is committed |
| Docker | running (needed for `dotnet test`: Testcontainers starts `postgres:17-alpine`) |

## Phase status

| Phase | State | Verification | Budget | Measured |
|---|---|---|---|---|
| 0 Scaffolding | committed `8bd3007` | PASS | 0:20 | 4 min |
| 1 Domain | committed `bb3d272` | PASS | 0:45 | 4 min |
| 2 Persistence | committed `bfdf748` | PASS | 0:50 | 12 min incl. refactors |
| 3 API foundation + compose | committed `a750c12` | PASS (NFR-04/17 manual) | 0:45 | 11 min |
| 4 Intake | committed `604b7aa` (+ `a778345`) | PASS | 1:00 | 13 min |
| 5 Lifecycle + transactional outbox writes | committed `2e37f17` | PASS (bl-verifier, arch-reviewer, built-in `/code-review`; run twice, second run after the follow-up) | 1:15 | 21 min (15 + 6) |
| 6 Reading | **not started** | | 0:25 | |
| 7 Notifications (delivery only) | not started | | 0:40 | |
| 8 README + wrap-up | not started | | 0:30 | |

Remaining planned budget: phases 6-8 = 1h 35m. Work so far has run far under budget.

## Verification now (run at the time of writing)

- `dotnet build DamageAssessment.slnx`: 0 warnings, 0 errors.
- `dotnet test`: 136 unit + 210 integration = **346 passed, 0 failed**.
- `scripts/check-architecture.sh`: OK (one justified warning: a polling `Task.Delay(20)` in `MigrationLockTests`).
- `scripts/bl-coverage.sh`: 75 rules, 61 cited by a test. Not cited, all for later phases: BL-81, BL-82, BL-83 (Phase 6), BL-92..BL-99, BL-93a, BL-100, BL-101 (Phase 7).
- Manual verification (NFR-04, NFR-17) was repeated after the advisory-lock change; record in the development log "Manual verification".

## Pending decisions

1. **OP-01** (`docs/requirements.md` section 6; log decision 26): the receipt date of the task is unconfirmed, so the 7-day deadline is unknown (PDF dated 2026-12-07). Needs the user.
2. Nothing else is open. OP-04 (strict order, BL-89) and OP-05 (advisory lock) were approved in Prompt 23 (log decision 22). Upcoming decisions 23-25 are inside the Plan and need approval only if they leave it.

## Known issues and notes for the README

Decided and recorded (details in the log: decisions 14, 17, 19, 20, 22, "Manual verification", AI mistakes 1-23):

- Validation runs before the idempotency lookup (BL-44): a retry that no longer validates gets `400`, not `200`.
- An unauthenticated request to an unknown route is `401`, not `404`; the body is read as JSON whatever the Content-Type.
- The first start on an empty database logs one EF `Error` line (probe of `__EFMigrationsHistory`). Harmless.
- Startup and migration log lines have no correlation id.
- `docker compose`: API port range `8080-8089`, DB `127.0.0.1:5433`; `docker compose port api 8080` shows the port.
- Migrations: PostgreSQL advisory lock on a non-pooled connection around `MigrateAsync` (EF's own lock was not enough with two migrations); production roles must not have `TRUNCATE`; keys are hashed in the DB.
- Order of checks on the change endpoints: 401, 404, 428, 412, 413, 400, 409 (BL-89). An empty `If-Match` is 428; any other mismatch is 412.
- Generate migrations only with the packages pinned in `Directory.Packages.props` (the global `dotnet-ef` is 10.0.12, the runtime 10.0.15; the snapshot annotation comes from the runtime).

Risks and reminders for Phase 6 (reading):

- Plan decision 10: keyset pagination on `(created_at_utc DESC, id DESC)`, cursor = base64url of `{ticks}.{id}`, bad cursor is `400` `invalid_filter`. Known limit for the README: a transaction that commits late with an earlier timestamp can appear on a page already passed.
- Filters per BL-83 (`status`/`route` exact-case enums, `countryCode` two upper-case letters, `createdFrom` inclusive, `createdTo` exclusive, `pageSize` 1-100). Query problems use `invalid_filter`.
- Tests: no skip or duplicate while inserting concurrently, rows with equal timestamps, bounds. Extend `OpenApiContractTests` for the list operation (T-15). `ResetRequestsAsync` already clears the outbox table.
- Phase 7 later: `OutboxEventEntity` setters are public for now; set delivery state through lease-token-guarded SQL or methods.

## Time (measured, `docs/development-log.md` "Time tracking")

- Total so far: **1h 39m of 8h 00m** (14 min unmeasured baseline), including this handoff turn.
- Warn at 7h, stop at 8h.

## Next steps

1. When the user says "start Phase 6": run `/implement-phase 6` (test first; it runs `/verify-phase 6`; built-in `/code-review` is only required for phases 4, 5, 7).
2. Then Phase 7 (delivery of the stored events, `/code-review` once), then Phase 8 (README, `/simplify` once).
3. Ask the user about OP-01 when convenient.

## Documentation map

See the table in [CLAUDE.md](../CLAUDE.md): [business-logic.md](business-logic.md) (BL rules), [requirements.md](requirements.md) (FR/NFR/T, open points), [Plan.md](Plan.md) (architecture, phases), [development-log.md](development-log.md) (progress, decision records, time, mistakes, commits), [ai/prompts.md](ai/prompts.md) (prompts). Workflow: `/implement-phase <n>`, `/verify-phase <n>`, `/handoff` (`.claude/skills/`).

## Resume prompt

```text
Continue the DamageAssessment project (take-home task, 8h limit, about 1h 40m used). Read CLAUDE.md and docs/handoff.md first, then check `git status` and `git log --oneline -5` so you work from the real state. Phases 0-5 are committed (HEAD 2e37f17). Phase 5 added the lifecycle endpoints and the transactional outbox writes; delivery is Phase 7. Decisions are recorded as numbered records in docs/development-log.md "Decisions". Do not commit, push or start Phase 6 without my approval. When I say so, run /implement-phase 6.
```

## Corrections made by this handoff

- `CLAUDE.md` status said Phase 5 was awaiting a commit; it is committed as `2e37f17`. Fixed.
- `docs/development-log.md` Git history table: added `2e37f17`.
