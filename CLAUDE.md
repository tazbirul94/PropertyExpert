# DamageAssessment

Multi-tenant ASP.NET Core service that accepts damage-assessment requests from insurers (corporations), validates them, routes each one, tracks its lifecycle, and never creates the same order twice, even under concurrent load and multiple API instances.

Source of truth: `Technical Task Damage Assessment Intake Service.pdf` (repo root; kept locally and **excluded from Git** via `.gitignore`, so never `git add -f` it). Its content is organised in `docs/business-logic.md` and `docs/requirements.md`. It is a take-home task followed by a live technical interview, so every line must be explainable and changeable by the author. If this file and the PDF disagree, the PDF wins; flag it.

## Status

**Phases 0-7 committed (see `git log`; Phase 5 = lifecycle + transactional outbox writes `2e37f17`, Phase 6 = reading `de582bf`, Phase 7 = webhook delivery `e0c2e8f`: dispatcher, leases, retries, worker; delivery is at-least-once, never exactly-once; outcomes are logged, BL-102). Swagger UI (decision 27) and the lease validation are committed (`61c8b49`). Phase 8 (README, requirements coverage, one `/simplify` pass, decision 28) is implemented and verified and awaits commit approval.** Next: nothing planned; the only open item is OP-01 (receipt date of the task). Current snapshot, open decisions and the resume prompt: [docs/handoff.md](docs/handoff.md) (written by `/handoff`). Phase table and budgets: `docs/Plan.md`. Update this section when a phase completes.

## Working rules for Claude

- Prefer a smaller, correct, well-reasoned solution over a broad, fragile one. If scope is cut, cut it deliberately and record it in `docs/development-log.md` (it feeds the README "what I left out").
- Time-box of about 6-8 hours of work. Do not gold-plate.
- Ask before taking a decision that is not in the PDF and is hard to reverse (library choice, DB engine, schema shape, error codes). Once approved, record it in `docs/development-log.md` "Decisions" as a decision record (status, context, options and trade-offs, decision and reasoning, refs; format described there; refs point to the Plan, BL ids and prompts, they do not copy them) and, if it affects day-to-day work, in this file. Decisions that are still open or coming are listed there too, with their status; a decision is never deleted, only marked superseded.
- Git is initialized (branch `main`). **Never commit or push without the user's explicit approval.** After each step: summarize the changes, show `git status`/diff summary, and suggest a meaningful commit message (imperative, scoped, explains why); wait for approval. After an approved commit, add it (hash, message, date) to the Git history table in `docs/development-log.md`.
- Work step by step: one small step at a time, verify it (build/test/run, or re-read the file for docs), and report the result before moving on.
- **Ask for approval before any major architectural decision or breaking change** (DB engine, ORM, project structure, public API shape, schema changes that alter existing migrations, dependency swaps). Present options with a recommendation and wait.
- **Time limit: 8 hours total** across all sessions (planning, implementation, testing, documentation). Track **measured** time, never estimates and never file timestamps: run `scripts/turn-time.sh start` as the first command of every working turn and `scripts/turn-time.sh end` as the last (it prints start, end and minutes by the rule below), then add a row (start, end, category, minutes) to the "Time tracking" table in `docs/development-log.md` and update the running total. Idle gaps between turns are not counted. Minutes for a turn = last `date` minus first `date` of that turn, rounded up to whole minutes, minimum 1; the End column is the last `date` output, never a guess. Keep the log tables chronological. Any time that was not measured must be labelled as such, never silently included. Tell the user when total reaches 7h (approaching limit), and **stop work at 8h**, summarizing what is done and what is cut.
- Do not initialize the .NET solution or start implementation until the user says so.
- Keep `docs/development-log.md` updated throughout the project: every step, decision, scope cut, AI mistake, time entry and approved commit goes in as it happens, not at the end.
- Keep this file current: whenever a decision is approved or the project structure changes, update CLAUDE.md in the same change.
- **Prompt logging:** append each of the user's actual prompts, verbatim, to `docs/ai/prompts.md` (numbered, never edited or summarized). Heading format `## Prompt N: YYYY-MM-DD HH:MM:SS` with the time from `date` at the first command of the turn. A prompt sent mid-turn gets its own entry.
- **Response logging (single rule, `docs/ai/responses.md`):** the real outputs of each turn are stored verbatim next to the prompt, with `scripts/log-response.sh <prompt number> "<label>" [file|-]` (it links the entry to the prompt and refuses a prompt that is not logged): the final reply to the user (`Reply`), each reviewer report as returned (`Reviewer: <agent>`), and the output of verification commands as printed (`Verification: <what ran>`). Never edit, summarize or reconstruct an entry, and never log text that was not produced; output that was not kept stays missing and the gap is stated. The log holds raw outputs only; decisions, progress, time and mistakes stay in `docs/development-log.md`, which links to `responses.md` instead of copying. Logging started with Prompt 32 (earlier turns have no preserved outputs; Prompts 30 and 31 were recovered from the live session and say so).
- **Development log:** after each meaningful step, update `docs/development-log.md` (progress, approved decisions, commit history).
- The README must say which AI tools were used and for what, and include one thing the AI got wrong and how it was caught. Record such incidents in the development log under "AI mistakes caught" as they happen.

## Tech stack and constraints

- **.NET 10 / C# 14**, ASP.NET Core Web API with controllers, EF Core + Npgsql, **PostgreSQL**, NUnit, Testcontainers, Docker Compose, built-in OpenAPI (plus Swagger UI at `/swagger` for development and local compose only, decision 27; `Swashbuckle.AspNetCore.SwaggerUI` is the only Swashbuckle package allowed, the generator packages stay forbidden), built-in structured (JSON) logging. Pin the SDK in `global.json`; name SDK and Docker versions in the README.
- **Architecture:** Clean Architecture, feature-organized (`AssessmentRequests`, `Corporations`, `Notifications`). Projects: `src/DamageAssessment.{Domain,Application,Infrastructure,Api}`, `tests/DamageAssessment.{UnitTests,IntegrationTests}`. Dependencies: Domain -> nothing; Application -> Domain; Infrastructure -> Application, Domain; Api -> Application, Infrastructure (composition root only); tests as in `docs/Plan.md`.
- **Simplicity:** SOLID, KISS, DRY, YAGNI. No MediatR, AutoMapper, FluentValidation, Serilog, generic repository/UoW, mocking library or FluentAssertions. Adding any other package needs approval and a stated reason.
- Docker: never rely on fixed host ports (configurable API range and DB host port, Testcontainers on random ports). Migrations never run inside an explicit transaction. Outbox: only failed deliveries count as attempts; results are written under the lease token. History is ordered by request version.
- The approved implementation plan (structure, 13 design decisions, phases 0-8, testing strategy) is in **`docs/Plan.md`**. Follow it; changes to it need approval and must be logged.
- Real relational DB: SQL Server preferred, PostgreSQL acceptable. **No in-memory storage**, including in tests.
- Schema through **versioned migrations**, never by hand. Document how migrations run and what happens when several API instances start at once (e.g. advisory lock or dedicated migrator step).
- `docker compose up` must start API + database + seed data with no further manual steps. Seed includes a webhook URL per corporation (can point at a fake receiver in compose).
- Tests: NUnit preferred. Run with one command (`dotnet test`) against the real DB engine (Testcontainers or compose DB). Inject the clock; tests must not depend on today's date.
- OpenAPI document, health endpoint, structured logs with a correlation id per request.
- No frontend.
- Any libraries are fine, but each notable one needs a stated reason (record in the log).

## Documentation map (read these, do not duplicate them here)

| Document | Holds |
|---|---|
| `Technical Task Damage Assessment Intake Service.pdf` | Original assignment (local, git-ignored). Source of truth; if any doc disagrees, the PDF wins: flag it. |
| [docs/business-logic.md](docs/business-logic.md) | All business rules with ids `BL-xx`, tagged [PDF] / [DEFINED] / [ASSUMED]: tenancy, validation, routing, idempotency, lifecycle, ETag, audit, reading, webhooks, errors, order of checks. |
| [docs/requirements.md](docs/requirements.md) | Functional (`FR-`), non-functional (`NFR-`), process (`PR-`) requirements, required tests (`T-`), cross-check findings and open points. |
| [docs/Plan.md](docs/Plan.md) | Approved architecture, design decisions, phases 0-8, testing strategy. |
| [docs/development-log.md](docs/development-log.md) | Progress, approved decisions, measured time, scope cuts, AI mistakes, commits. |
| [docs/ai/prompts.md](docs/ai/prompts.md) | Verbatim user prompts. |
| [docs/ai/responses.md](docs/ai/responses.md) | Verbatim AI replies, reviewer reports and verification outputs, linked to their prompts (`scripts/log-response.sh`). |
| [docs/handoff.md](docs/handoff.md) | Snapshot for a new session: real git/test state, pending decisions, next steps, resume prompt. Regenerate with `/handoff`; never edit by hand. |

Rules for using them:
- Before implementing or changing a behaviour, read the relevant `BL-xx` rules; reference the rule id in tests and commit messages.
- Business rules change only in `docs/business-logic.md` (and requirements/Plan if affected), after user approval. Never copy rules into this file.
- `[PDF]` / `[DEFINED]` / `[APPROVED]` tags in the business rules show where a rule comes from; any new assumption must be tagged `[ASSUMED]`, raised with the user and approved before building on it. Open points: `docs/requirements.md` section 6.

## Workflow: skills, agents, rules (single workflow; keep it simple)

Environment check (2026-12-13): the Superpowers and GSD plugins are **not installed** on this machine (only `watermarks-remover` is) and were not added without asking. Their roles are covered below by project files and built-in Claude Code features. If the user installs them later, do not run their planning/execution workflows in parallel: `docs/Plan.md` is the only plan and `/implement-phase` the only loop; their TDD, debugging or verification skills may be used inside a step.

| When | Use | Notes |
|---|---|---|
| Starting a phase (only when the user says so) | `/implement-phase <n>` (`.claude/skills/implement-phase`) | Test-first loop, approval gates, logs, commit proposal. Never starts by itself. |
| Verifying a phase (called by implement-phase, or on request) | `/verify-phase <n>` (`.claude/skills/verify-phase`) | Build, tests, scripts, then both agents in parallel; PASS/FAIL. The only place verification is defined. |
| Ending a session, or before a long break | `/handoff` (`.claude/skills/handoff`) | Rewrites `docs/handoff.md` from the real git/test/log state and gives a resume prompt. Never commits. |
| Does the code match business rules / requirements? | agent `bl-verifier` | Read-only; BL rule -> code -> test table; checks the PDF if doubtful. |
| Does the code match the architecture and stay simple? | agent `arch-reviewer` | Read-only; layers, packages, Plan decisions, YAGNI/DRY/SOLID. |
| Concurrency-critical phases 4, 5, 7 | built-in `/code-review` (once, on the diff) | Correctness bugs. Phase 8: built-in `/simplify` once. |
| Searching the repo | built-in Explore agent | Search only. No agents for implementation. |
| Unplanned decision, new package/abstraction, breaking change | AskUserQuestion | Options plus a recommendation; log the answer. |
| Debugging a failing test | no special skill | Reproduce, read the failure, fix the cause, add a regression test citing the BL id. |

Rules in `.claude/rules/` load automatically by path: `architecture.md` (for `src/**`) and `testing.md` (for `tests/**`). They point to the Plan and docs; they do not restate business rules.

**Final-state rule** (`.claude/skills/verify-phase/final-state-rule.md`, the single source, linked from both skills): build and the full test suite run after the last code edit, reviewer fixes included, and no verdict or hand-over is given for code that changed since; `scripts/code-fingerprint.sh` proves it.

Scripts (deterministic checks, run by `/verify-phase`, usable any time): `scripts/code-fingerprint.sh` (hash of all code files), `scripts/check-architecture.sh` (layers, forbidden packages, system clock, money types, fixed ports), `scripts/bl-coverage.sh` (BL rules not yet cited by a test), `scripts/turn-time.sh` (measured time), `scripts/log-response.sh` (appends a real output to `docs/ai/responses.md`). Permissions in `.claude/settings.json`: build, test, git read commands and these scripts are allowed; `git commit`, `git push`, `git add -f` and `docker compose down -v` always ask.

Per-turn routine: `scripts/turn-time.sh start` -> append the prompt to `docs/ai/prompts.md` -> work (log each reviewer report and each verification output with `scripts/log-response.sh` as it arrives) -> update `docs/development-log.md` -> `scripts/turn-time.sh end` -> log the final reply with `scripts/log-response.sh <n> Reply -` and send the same text -> summarize and suggest a commit message -> wait for approval.

## Development standards

- Layered/clean structure with small, focused classes; domain rules (routing, validation, lifecycle) are pure and unit-testable, with the clock injected (`TimeProvider`).
- Nullable reference types on; warnings as errors where practical; async all the way with `CancellationToken`.
- Use `decimal` for money. Never `double`.
- All time in UTC.
- No business logic in controllers/endpoints. No hard-coded thresholds, countries or corporation data in code.
- Concurrency guarantees come from the database (unique constraints, row version/ETag, `SKIP LOCKED`-style claiming for the outbox), not from in-process locks.
- Never log API keys or secrets. Every log line carries the correlation id.
- **One top-level type per file, file named after the type** (generated code, EF `Migrations/` and `Program.cs` exempt), in `src/` and `tests/`; keep the feature-based folder structure. Enforced by `scripts/check-architecture.sh` and `arch-reviewer`; details in `.claude/rules/architecture.md`.
- **Aggregates protect their invariants:** private collections exposed only as read-only wrappers, private setters, copy-in, intention-revealing methods with guard clauses; each exposed collection has a mutation test. Rule text: `.claude/rules/architecture.md`.
- Small, focused commits with meaningful messages ("commit as you work; we read the history").
- Code and comments in English; comments explain why, not what.

## Deliverables

Git repo with source, tests, README, docker-compose, and this agent config plus `docs/`. README covers: build/test/run, SDK + Docker versions, design decisions and rejected alternatives, idempotency guarantee and its limits, migrations and multi-instance startup, error codes / `routingReason` values / audit trigger names, event ordering and worker behaviour, what was left out and production steps (key storage, observability, scaling the worker), tests rationale, AI usage (with one mistake caught).

## Repository layout (update when it changes)

```
CLAUDE.md
.gitignore  .editorconfig
global.json                # SDK 10.0.100, rollForward latestFeature
Directory.Build.props      # net10.0, C# 14, nullable, warnings as errors, analysis level latest-recommended
Directory.Packages.props   # central package versions (add a package only when a phase needs it)
DamageAssessment.slnx
.claude/                   # settings.json, rules/ (architecture, testing), skills/ (implement-phase, verify-phase), agents/ (bl-verifier, arch-reviewer)
scripts/                   # code-fingerprint.sh, check-architecture.sh, bl-coverage.sh, turn-time.sh, log-response.sh
Technical Task Damage Assessment Intake Service.pdf   # local only, git-ignored
docs/                      # Plan.md, business-logic.md, requirements.md, development-log.md, ai/prompts.md, ai/responses.md
src/
  DamageAssessment.Domain/           # no references. AssessmentRequests/ (one file per type: AssessmentRequest aggregate, IntakeData, ChangeResult, HistoryEntry, RoutingPolicy, RoutingDecision and the enums DamageType, DocumentType, ReviewRoute, AssessmentStatus, TransitionAction, MissingDocument, RoutingReason, AuditTrigger), Corporations/ (RoutingConfiguration)
  DamageAssessment.Application/      # -> Domain; AddApplication() in DependencyInjection.cs. AssessmentRequests/ holds only what several use cases share (IAssessmentRequestRepository port, AssessmentRequestErrors, ETag) and one sub-folder per responsibility: Intake/ (CreateAssessmentRequestHandler, IntakeOutcome), Lifecycle/ (AddDocumentsHandler, TransitionHandler, ChangeGuard, BodyReader), Queries/ (GetAssessmentRequestHandler, GetHistoryHandler, ListAssessmentRequestsHandler, AssessmentRequestPage), Validation/ (hand parsing of raw input into validated values and the parsed results: IntakeParser, ParsedIntake, ListQueryParser, ListRequestsQuery, RequestFilter, PageCursor, JsonFields, JsonBody, DocumentList). Folder dependencies run one way: Intake, Lifecycle and Queries use Validation; Validation uses none of them. Common/ (ErrorCodes, Result/Results, AppError, ErrorKind, FieldError, IDatabaseProbe), Corporations/ (ICorporationDirectory, CountryRouting), Notifications/ (OutboxDispatcher (logs every delivery outcome, BL-102; Application references `Microsoft.Extensions.Logging.Abstractions`), IOutboxStore, IWebhookSender, DeliveryPolicy, OutboxDelivery, DeliveryResult)
  DamageAssessment.Infrastructure/   # -> Application, Domain; AddInfrastructure(connectionString). AssessmentRequests/ (EF mapping of the aggregate + owned history), Corporations/ (one file per config entity and per EF mapping), Persistence/ (AppDbContext, DatabaseMigration, Migrations/InitialCreate with trigger + seed); AssessmentRequests/AssessmentRequestRepository (tenant-scoped reads, keyset list, one SaveChanges per change with the outbox rows), Corporations/CorporationDirectory, Notifications/ (OutboxEventEntity with private setters + configuration, OutboxStatus, OutboxEventTypes, OutboxStore, HttpWebhookSender, WebhookPayload), Persistence/DatabaseMigration (advisory lock), DatabaseProbe, migration AddOutbox
  DamageAssessment.Api/              # -> Application, Infrastructure; Program.cs (wiring, pipeline order: correlation id, exception handler, status pages, authentication, authorization). AssessmentRequests/AssessmentRequestsController (thin: read, call one handler, map the result) and AssessmentRequests/Contracts/ (the wire contract, one type per file: request-body documentation records AddDocumentsBody, CreateAssessmentRequestBody, TransitionBody; responses AssessmentRequestResponse, AssessmentRequestListResponse, HistoryResponse, HistoryEntryResponse). Notifications/OutboxWorker (BackgroundService; `Outbox:WorkerEnabled`), Common/ (ApiKeyAuthenticationHandler, CorrelationIdMiddleware, ProblemDetailsCustomization, ProblemExtensions, DatabaseHealthCheck, ApiDocumentTransformer, ApiOperationTransformer, ApiProblemDetails, BoundedBodyReader, RequiresIfMatchAttribute, DocumentedRequestBodyAttribute, DocumentedQueryParameterAttribute, RequestLimits)
tests/
  DamageAssessment.UnitTests/        # -> Domain, Application; Architecture/DependencyRulesTests.cs, AssessmentRequests/ (routing, creation, lifecycle, document tests)
  DamageAssessment.IntegrationTests/ # -> Api, Infrastructure; Infrastructure/ (PostgresFixture = one postgres:17-alpine container per run, TestApiFactory with FakeTimeProvider, SeededCorporations), Persistence/ (seed, request persistence, migration race tests), Api/ (API key, correlation id, problem details, health, OpenAPI contract tests), ProbeController (test-only /api/test endpoints), CapturingLoggerProvider, ApiHostSmokeTests
Dockerfile  docker-compose.yml  .env.example  .dockerignore   # Phase 3
README.md                  # Phase 8: how to build/test/run, decisions, limits, production steps, AI usage
```

## Commands

```
dotnet build DamageAssessment.slnx                 # warnings are errors
dotnet test DamageAssessment.slnx                  # unit + integration (Docker must be running: Testcontainers starts postgres:17-alpine)
dotnet ef migrations add <Name> -p src/DamageAssessment.Infrastructure -s src/DamageAssessment.Infrastructure -o Persistence/Migrations   # new migration (global dotnet-ef 10.x)
scripts/check-architecture.sh                      # layer/package/clock/money/port/one-type-per-file rules
scripts/bl-coverage.sh                             # business rules not yet cited by a test
scripts/turn-time.sh start | end                   # measured time for the development log
scripts/log-response.sh <n> "<label>" [file|-]     # append a verbatim reply / reviewer report / verification output to docs/ai/responses.md
```

docker compose up -d --build                      # API + PostgreSQL + webhook echo receiver; host ports env-configurable (.env.example)
docker compose port api 8080                       # the host port Docker chose for the API; Swagger UI is at http://localhost:<port>/swagger (Swagger:Enabled, compose and Development only)
docker compose down -v                             # stop and delete the database volume

Development seed (migration `InitialCreate`): corporations A (`a0000000-0000-0000-0000-00000000000a`, key `dev-key-corporation-a`) and B (`b0000000-0000-0000-0000-00000000000b`, key `dev-key-corporation-b`); only SHA-256 hashes are stored. Webhook URLs `http://webhook-receiver:8080/hooks/corporation-a|b` (compose echo receiver, Phase 3).
