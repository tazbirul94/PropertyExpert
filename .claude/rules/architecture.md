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
- **One top-level type per file, the file named after the type** (class, record, enum, interface; nested types stay with their owner). Exempt: generated code, `Migrations/`, `Program.cs`. `scripts/check-architecture.sh` enforces it. Each type has one reason to change (SOLID); do not add a second type to an existing file "because it is small".
- **Aggregates own their state (encapsulation).** Collections are private fields exposed only as `.AsReadOnly()` wrappers: never return the `List<T>` itself as `IReadOnlyList<T>`/`IEnumerable<T>` (a cast bypasses version, history and limits); copy incoming collections; setters are private; state changes only through intention-revealing methods that check invariants first (guard clauses, early returns, small private methods) and return a result enum (Domain `ChangeResult`, mapped by Application to `Result<T>`), not exceptions, for expected rejections; guard exceptions are for caller bugs only. Creation goes through the factory method. Domain stays free of HTTP, EF and clock. Every collection backed by aggregate state has a test that casting it and mutating it throws (`AggregateEncapsulationTests`). No extra patterns (no specification/visitor/state classes) while a `switch` expression is enough.
- Features are folders (`AssessmentRequests`, `Corporations`, `Notifications`); keep `Common/` small. One small class per use case, no MediatR, no generic repository, no AutoMapper.
- A new package, project, layer or abstraction needs user approval and a log entry. YAGNI: if only one implementation exists and no test needs a seam, do not add an interface.
- Never log API keys. Every log line has the correlation id (scope). Host ports in compose stay env-configurable.
