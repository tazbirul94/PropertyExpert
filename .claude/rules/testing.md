---
paths:
  - "tests/**"
---
# Testing rules for `tests/` (source: docs/Plan.md "Testing strategy", docs/requirements.md section 4)

- NUnit constraints (`Assert.That(..., Is...)`); no mocking library, no FluentAssertions. Use hand-written fakes only for ports that are not the database (clock, webhook receiver).
- One top-level type per file, named after the type, in tests too (fixtures, factories, test data, test classes); see `.claude/rules/architecture.md`.
- Every collection an aggregate exposes needs a test proving it cannot be mutated from outside (cast to `IList<T>`/`ICollection<T>` and expect `NotSupportedException`) and that changing the caller's input list afterwards changes nothing; see the encapsulation rule in `.claude/rules/architecture.md`.
- Test first: write the failing test for the rule, see it fail for the right reason, then implement.
- Every test cites the rule it proves: `[Property("Rule", "BL-45")]` (one or more). `scripts/bl-coverage.sh` lists rules no test cites. Name tests `Method_Scenario_Expected`.
- UnitTests: no database, no HTTP, no clock. IntegrationTests: real PostgreSQL through Testcontainers (one container per run), full HTTP pipeline via `WebApplicationFactory`; clean only assessment/history/outbox tables between tests, never configuration/seed tables.
- Clock: `FakeTimeProvider` everywhere. Never read the system date; `scripts/check-architecture.sh` flags it.
- Concurrency tests: `Task.WhenAll` with a start barrier, assert counts in the database (one 201, one row; one winning transition). No `Thread.Sleep`; poll with a timeout only when unavoidable.
- Webhook tests call the dispatcher directly with a controllable in-test receiver; the hosted worker gets one smoke test.
- Docker must be running for IntegrationTests; if it is not, say so and stop, do not skip silently.
