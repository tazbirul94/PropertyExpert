# Final-state rule (single source; `implement-phase` and `verify-phase` only link here)

**A phase may be reported as verified, passed or ready to commit only for the exact code that was built and tested.** Results of earlier runs say nothing about code edited afterwards.

1. **Code** means anything under `src/`, `tests/`, `scripts/`, plus `global.json`, `Directory.*.props`, `*.slnx`, `Dockerfile`, `docker-compose.yml` (the list `scripts/code-fingerprint.sh` hashes). Documentation-only edits are not code.
2. **After the last code edit**, whatever caused it (a feature, a failing test, a reviewer or `/code-review` fix, a "one-line" or "trivial" change, a rename, a formatting change), run, in this order:
   `dotnet build DamageAssessment.slnx` (0 warnings, 0 errors), `dotnet test DamageAssessment.slnx` (the full solution, never a filter), `scripts/check-architecture.sh`, then `scripts/code-fingerprint.sh`. Note the hash and the test counts.
3. **Before writing any verdict or hand-over**, run `scripts/code-fingerprint.sh` again. If the hash differs from the one noted in step 2, code changed after the last test run: go back to step 2. Do not report a verdict, and do not describe a change as "too small to retest".
4. **Reviewer fixes** (`bl-verifier`, `arch-reviewer`, `/code-review`) are code edits like any other: apply, then step 2. A reviewer's PASS covers the code it read; say so when a fix was applied after it. Rerun that reviewer only if the fix changed behaviour beyond what it asked for.
5. **The verdict states the evidence**: build result, test counts, architecture result and that the fingerprint matched. If it did not match, or any step failed, the verdict is FAIL (or "not verified"), never PASS.
6. Do not commit, and do not ask for commit approval, before this holds.
