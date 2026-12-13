---
paths:
  - "src/**"
---
# Architecture rules for `src/` (source: docs/Plan.md; do not restate business rules here)

- Layers: Domain -> nothing; Application -> Domain; Infrastructure -> Application, Domain; Api -> Application, Infrastructure (wiring only). Run `scripts/check-architecture.sh` after any change to a `.csproj` or a `using`.
- Domain and Application never reference EF Core, Npgsql or ASP.NET types. Persistence concerns (unique violation, concurrency token, `SKIP LOCKED`) stay in Infrastructure and reach Application as `Result<T>` errors or port return values.
- Controllers are thin: read headers/body, call one Application handler, map `Result<T>` to HTTP. No business logic, no `DbContext`.
- Request bodies are parsed by hand into a field-error collector (Plan decision 3). Do not add model binding, FluentValidation or attribute validation for these bodies. Keep the OpenAPI documentation records in sync (decision 13a).
- Expected failures are `Result<T>` with an `AppError` code from docs/business-logic.md BL-88. Exceptions are for bugs only.
- Time: inject `TimeProvider`; never `DateTime.Now/UtcNow`. Money: `decimal`. Ids: `Guid.CreateVersion7()`. Enums stored as strings.
- Guarantees come from the database: unique index for idempotency, `version` concurrency token for ETag, history trigger, outbox lease token. No in-process locks as a correctness mechanism.
- Features are folders (`AssessmentRequests`, `Corporations`, `Notifications`); keep `Common/` small. One small class per use case, no MediatR, no generic repository, no AutoMapper.
- A new package, project, layer or abstraction needs user approval and a log entry. YAGNI: if only one implementation exists and no test needs a seam, do not add an interface.
- Never log API keys. Every log line has the correlation id (scope). Host ports in compose stay env-configurable.
