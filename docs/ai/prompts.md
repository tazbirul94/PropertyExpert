# Prompts

Verbatim log of the user's prompts, in order. Append only; do not edit or summarize.

---

## Prompt 1: 2026-12-13

```text
I want to develop a new .NET project called DamageAssessment based on the attached Technical Task Damage Assessment Intake Service.pdf.

Create an initial CLAUDE.md following Claude Code best practices with the project context, constraints, development standards and rules. Keep it updated whenever we make new decisions or change the project structure.

Maintain all my actual prompts in docs/ai/prompts.md and document development progress, approved decisions and Git commit history in docs/development-log.md.

For now, only prepare the initial Claude Code configuration and documentation structure. Do not initialize the .NET solution or implement anything yet.
```

---

## Prompt 2: 2026-12-13

```text
Initialize Git and maintain the actual development and commit history in docs/development-log.md. Always summarize changes and suggest meaningful commit messages, but do not commit or push without my approval. Proceed step by step, verify each step and ask for my approval before making any major architectural decision or breaking change.
Track the actual time spent across all sessions, including planning, implementation, testing and documentation. Inform me when approaching the 8-hour limit and stop once it is reached.
Update CLAUDE.md with these rules and follow them throughout development. Do not initialize the .NET solution or start implementation yet.
Do not initialize the .NET solution or start implementation yet.
```

(The `/autocompact auto all` command that preceded this prompt was a Claude Code setting change, not a prompt.)

---

## Prompt 3: 2026-12-13

```text
Keep the initial setup as a single commit with the message chore: initialize project documentation and development workflow. also keep the assignment PDF locally but exclude it from Git. Keep the .gitignore and proceed with the commit. Moreover, track actual working time rather than estimating it from file timestamps. Keep the development log updated throughout the project.
```

---

## Prompt 4: 2026-12-13

```text
now I want to plan the implementation of DamageAssessment based on the documented requirements. I want to use .NET 10, C# 14, ASP.NET Core Web API with Controllers, EF Core, PostgreSQL, NUnit, Testcontainers, Docker Compose, OpenAPI and structured logging.
Follow Clean Architecture with feature-based organization, having API, Application, Domain and Infrastructure projects under src/ and UnitTests and IntegrationTests under tests/. Prepare the complete project structure, dependency rules, implementation phases and testing strategy. Follow SOLID, KISS, DRY and YAGNI, but keep things simple and avoid unnecessary abstractions and dependencies.
```

---


---

## Prompt 6: 2026-12-13

```text
Before starting the implementation, extract the complete business logic into docs/business-logic.md and all functional and non-functional requirements into docs/requirements.md. Cross check both documents against the original PDF and docs/Plan.md. Update CLAUDE.md with the documentation references instead of duplicating the business rules. Let me know if you find any missing requirements or inconsistencies. Do not start implementation yet.
```

---

## Prompt 7: 2026-12-13

```text
I approve the audit history trigger, error codes, anonymous health and OpenAPI access, and the remaining business logic assumptions. For the outbox, count failed deliveries, not lease acquisitions. Ensure safe lease recovery and tenant-independent delivery. Allow trailing zeros for amounts, document numeric limits and use request versions for audit ordering.

Handle Docker port conflicts, document manually parsed request schemas in OpenAPI and verify PostgreSQL migration locking. Update the relevant documentation, fix the development log and time tracking inconsistencies and commit all pending changes together. Do not start implementation yet.
```
