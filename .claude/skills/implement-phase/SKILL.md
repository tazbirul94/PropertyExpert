---
name: implement-phase
description: Implement one phase (0-8) of docs/Plan.md test-first, verify it, update the logs and propose a commit. Only when the user explicitly invokes it with a phase number.
argument-hint: "<phase number 0-8>"
disable-model-invocation: true
---
# Implement phase $ARGUMENTS

The only implementation workflow of this project. `docs/Plan.md` is the single plan; do not start another planning workflow.

**Standing instructions (the user does not repeat them per phase):** whatever the invoking prompt adds, every run also does steps 4-6 on its own: run `verify-phase` for this phase number, fix every finding and rerun until PASS, run `dotnet build` and `dotnet test` (both green, 0 warnings) **on the final code, as defined by the [final-state rule](../verify-phase/final-state-rule.md)**, update the documentation and the development log, and report blockers or open questions to the user as soon as they appear (AskUserQuestion for decisions). **Never commit, push or start the next phase without the user's approval.**

0. **Gate.** Run `scripts/turn-time.sh start`. Read the total in `docs/development-log.md`: at 7h warn the user, at 8h stop and summarize. Confirm the previous phase is verified and committed (or the user said to proceed). Refuse to start a phase out of order unless the user says so.
1. **Scope.** Read the phase row in `docs/Plan.md`, the design decisions it cites, the FR/NFR/T rows in `docs/requirements.md` with `P$ARGUMENTS`, and every BL rule they reference. `.claude/rules/*.md` apply automatically when you touch `src/` or `tests/`.
2. **Approval gate.** If the phase needs something not in the Plan (new package, project, abstraction, schema deviation, behaviour not covered by a BL rule or an [ASSUMED] rule), stop and ask the user with options and a recommendation (AskUserQuestion). Record the answer in the log.
3. **Build in small steps, test first**, following the coding rules in `.claude/rules/` (including aggregate encapsulation). For each rule or sub-feature: write the failing test citing `[Property("Rule", "BL-xx")]`, see it fail, implement the minimum, make it pass, refactor. Run `dotnet build` and the relevant tests after each step. Use the Explore agent only to search the repo; do not spawn agents for implementation.
4. **Verify.** Run the `verify-phase` skill with this phase number. Fix every BLOCKER and SHOULD-FIX it reports, then rerun it until PASS. For phases 4, 5 and 7 (concurrency-critical) also run the built-in `/code-review` once on the diff and fix confirmed bugs. For phase 8 run `/simplify` once.
5. **Document.** Update `docs/development-log.md` (progress row, decision records with status and trade-offs as described in its "Decisions" section, scope cuts, AI mistakes caught, time via `scripts/turn-time.sh end`), `CLAUDE.md` (status, layout, commands) and `docs/ai/prompts.md` (the invoking prompt, verbatim). Outputs are logged under the single rule in `CLAUDE.md` "Response logging" (`scripts/log-response.sh`): reviewer reports and verification outputs as they arrive, the final reply before it is sent; the log links to `docs/ai/responses.md` and does not copy it. Add to the README notes in the log whatever the final README must say.
6. **Hand over.** Only after the final-state rule holds for the code as it is now. Summarize what changed, show `git status` and the diff summary, state the verify-phase verdict, the time used and the running total, and suggest a commit message. Do not commit or push; wait for approval.
