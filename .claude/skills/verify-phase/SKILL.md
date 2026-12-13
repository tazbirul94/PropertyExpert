---
name: verify-phase
description: Verify a finished implementation phase (0-8) against docs/Plan.md, docs/business-logic.md and docs/requirements.md. Runs build, tests, the architecture script and the two read-only reviewer agents, then reports PASS or FAIL. Use before proposing a commit.
argument-hint: "<phase number 0-8>"
---
# Verify phase $ARGUMENTS

Single place where a phase is verified. Do not duplicate these checks elsewhere.

**Final-state rule:** [final-state-rule.md](final-state-rule.md) decides when a result may be reported. Follow it for every run of this skill; in particular, a reviewer fix applied after the build and tests means they must be run again before PASS.

1. Scope: read the phase row in `docs/Plan.md` and the matching FR/NFR/T rows in `docs/requirements.md` (Plan column `P$ARGUMENTS`).
2. Mechanical checks (run, show results; skip those that need a solution that does not exist yet, saying so):
   - `dotnet build` (warnings are errors) and `dotnet test` (Docker must be running from Phase 2; if not, FAIL with that reason).
   - `scripts/check-architecture.sh` and `scripts/bl-coverage.sh`.
   - **Manual verification** is accepted only for a rule the user explicitly approved for it (list: `docs/development-log.md`, section "Manual verification"), and only if the commands and their actual results are recorded there. Run it again when the code it covers changes. Otherwise a rule without an automated test stays a gap.
3. Launch the two agents in parallel in one message, each with the phase number: `bl-verifier` (business logic and traceability) and `arch-reviewer` (architecture and simplicity). Pass them nothing else; they read the docs themselves.
3a. **Log the evidence** (`CLAUDE.md` "Response logging"): pipe each reviewer report, exactly as returned, to `scripts/log-response.sh <prompt number> "Reviewer: <agent>" -`, and the final build, test, architecture and fingerprint output to `scripts/log-response.sh <prompt number> "Verification: <what ran>" -`. Do not summarize, trim or reconstruct either.
4. Documentation check: `docs/development-log.md` has the progress row, decision records (index entry, status, options and reasoning, refs), scope cuts and time row for this phase; `CLAUDE.md` status, layout and commands match reality; the invoking prompt is in `docs/ai/prompts.md`.
5. Report: one table (check, result), then BLOCKERS first. Any aggregate exposing a mutable collection, or lacking its mutation test (`.claude/rules/architecture.md`, encapsulation), is a blocker. Verdict PASS only if there are no blockers, build and tests are green **for the final code (final-state rule, including the matching fingerprint)** and every phase rule has code and a test. Do not fix findings inside this skill; list them. Do not commit.
