# Development Log

Maintained alongside the code. Newest entries at the bottom of each section.

## Progress

| Date | Step | Notes |
|---|---|---|
| 2026-12-13 | Project setup | Created `CLAUDE.md`, `docs/ai/prompts.md`, `docs/development-log.md` from the technical task PDF. No .NET solution yet. |
| 2026-12-13 | Git + workflow rules | `git init` (branch `main`), added `.gitignore`, added workflow and time-tracking rules to `CLAUDE.md`. No commits yet, awaiting approval. |
| 2026-12-13 | Initial commit | Assignment PDF git-ignored (kept locally), measured time tracking adopted, single initial commit approved by the user. |

## Approved decisions

| # | Date | Decision | Alternatives considered | Why |
|---|---|---|---|---|
| 1 | 2026-12-13 | Project name is `DamageAssessment`; docs structure as above. | n/a | Requested by the user. |
| 2 | 2026-12-13 | Workflow: no commit/push without approval; step-by-step with verification; approval needed for major architectural decisions and breaking changes; 8-hour hard limit with time tracking. | n/a | Requested by the user. |
| 3 | 2026-12-13 | Assignment PDF stays local and is git-ignored; initial setup is a single commit; time is measured with `date`, not estimated. | Committing the PDF | Requested by the user. |

Open decisions still to make (not yet approved): .NET version, DB engine (SQL Server vs PostgreSQL), ORM/data access, migration tool and multi-instance migration strategy, idempotency mechanism, outbox worker claiming strategy, cursor format, error codes, `routingReason` values, audit trigger names, test approach (Testcontainers vs compose DB).

## Time tracking

Hard limit: **8 hours** of actual work across all sessions (planning, implementation, testing, documentation). Warn at 7h, and stop at 8h. Times are measured wall-clock (CET) from `date` at the start and end of each working turn, never estimated from file timestamps; the running total is updated at the end of every working turn. Idle gaps between turns are not counted.

| Date | Start | End | Category | Minutes | Notes |
|---|---|---|---|---|---|
| 2026-12-13 | ? | 11:56 | Planning/docs | 14 (unmeasured) | Turns 1-2 (read PDF, created config + docs, git init) before measured tracking began. Estimated from the PDF's file time; counted conservatively, not measured. |
| 2026-12-13 | 11:56 | TBD | Docs/git | TBD | Turn 3: PDF excluded from Git, tracking rules, first commit. |

**Total so far: 0h 14m of 8h 00m** (14m unmeasured baseline; measured tracking from 11:56)

## Scope cuts

None yet. Record every deliberate cut here, with the reason (feeds the README).

## AI mistakes caught

None yet. The README requires at least one example of something the AI got wrong and how it was caught.

## Git commit history

Repository initialized 2026-12-13 on branch `main`. No commits yet.

| Date | Commit | Message |
|---|---|---|
| | | |
