---
name: handoff
description: Write a handoff document so work can continue in a new session without losing context, built from the real state of the repository (git, build, tests, project docs) plus a short resume prompt. Works in any project. Only when the user types /handoff.
disable-model-invocation: true
---
# Handoff

Writes one snapshot document and a short resume prompt. It reports what is, never what was planned or assumed: every fact comes from a command run now or a file read now. It links to the project's documents instead of copying them, and it does not repeat what other skills or scripts already check. It never commits, pushes or starts the next piece of work.

**Project-specific names are discovered, not built in.** Take the build, test and check commands, the documentation map, the phase or task list and the time or budget rules from the project's `CLAUDE.md` (or `README`, `package.json`, `Makefile`, solution files if `CLAUDE.md` is silent). Use the project's own scripts and skills where they exist (for example a time script or a verify skill: read their last result from the log, run them only if the user asks). If something cannot be found, write "unknown" and the command that would find out.

1. **Measure.** Run, and keep the output you cite: `git branch --show-current`, `git log --format='%h %ad %s' --date=format:'%Y-%m-%d %H:%M' -10`, `git status --short`, `git diff --stat HEAD`; the project's build, test and static-check commands (counts per test project, warnings); whether the services the tests need are running (for example `docker info`). If the project tracks working time with a script, call its start command first and its end command last.
2. **Read.** The project's progress or decision log, its plan, its open points, and any `ASSUMED`, `TODO`, `awaiting` or `needs approval` markers (grep), plus the status section of `CLAUDE.md`.
3. **Reconcile.** Where a document disagrees with git or the tests (status line, commit table, test count, work marked uncommitted that is committed), correct the document in place and list each correction in the handoff. Never guess.
4. **Write the handoff** to the path the project names for it, default `docs/handoff.md`, overwriting (it is a snapshot; git keeps history). Sections, short, tables where useful:
   - **Snapshot**: date and time, branch, HEAD, working tree, services up or not.
   - **Work status**: one row per phase or task: state (committed with hash, done but uncommitted, not started), last verification verdict, budget versus measured time.
   - **Verification now**: build, tests, static checks, uncovered requirements.
   - **Pending decisions**: every open approval or question, where it is recorded, who decides.
   - **Known issues and notes** for the final documentation, and risks for the next piece of work.
   - **Time**: used, remaining, limits.
   - **Next steps**: ordered, with links.
   - **Documentation map**: links only.
   - **Resume prompt**: 5-8 lines to paste into a new session.
5. **Link it.** Ensure `CLAUDE.md` has one row for the handoff in its documentation map and one pointer in its status section; add them only if missing and keep handoff content out of `CLAUDE.md`.
6. **Record and report.** Add the turn to the project's log and prompt log if it keeps them, then show the user the resume prompt and the pending decisions. Do not commit; wait for approval.
