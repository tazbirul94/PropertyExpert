# Business Logic

Complete business rules of the Damage Assessment Intake Service, extracted from `Technical Task Damage Assessment Intake Service.pdf` (the source of truth, local only). Design choices live in [Plan.md](Plan.md); requirement list and traceability in [requirements.md](requirements.md).

Conventions:
- **[PDF]** = stated in the task. **[DEFINED]** = the task says "you define it"; the value is ours and goes into the README. **[APPROVED]** = the task is silent or ambiguous; our interpretation, confirmed by the user on 2026-12-13 (these were [APPROVED] in the first version).
- Rule ids (`BL-xx`) are stable references for tests and commits.

## 1. Tenancy and authentication

- BL-01 [PDF] Every request belongs to exactly one corporation (an insurer). The caller sends `X-Api-Key`; the corporation is resolved from the key.
- BL-02 [PDF] Missing or unknown key: `401 Unauthorized`.
- BL-03 [PDF] A corporation never sees or changes another corporation's data. Asking for another corporation's request or its history returns `404 Not Found`, never `403`.
- BL-04 [PDF] `externalOrderId` is unique per corporation, not globally; two corporations may use the same value.
- BL-05 [PDF] Seed at least corporations A and B, each with its own API key, both configured for DE, AU, US. Keys in seed or config are acceptable; the README explains production storage and rotation.
- BL-06 [APPROVED] `/health` and `/openapi/v1.json` do not need an API key (they belong to no corporation). Every `/api/**` endpoint does.

## 2. Reference data (all in the database)

- BL-10 [PDF] Countries with their currency: DE/EUR, AU/AUD, US/USD.
- BL-11 [PDF] Default expert-review threshold, in the country's currency: DE 10 000, AU 12 000, US 15 000.
- BL-12 [PDF] A corporation may override the threshold for a country.
- BL-13 [PDF] Each corporation has a list of damage types that always need an expert.
- BL-14 [PDF] Each corporation has a webhook URL (may be empty).
- BL-15 [PDF] Seed values:

| Corporation | Threshold override | Always-expert damage types |
|---|---|---|
| A | none | Fire |
| B | DE = 5 000 | Fire, Storm |

- BL-16 [PDF] Thresholds, overrides, countries (with currencies), always-expert lists and corporations live in the database. Changing them or adding a country or corporation needs neither a code change nor a redeploy.
- BL-17 [PDF] A configuration change applies to new requests only. An existing request keeps the route it was given (the route is persisted and never recomputed, except by BL-62).

## 3. Intake and validation

Endpoint: `POST /api/assessment-requests`.

### 3.1 Fields

| Field | Required | Valid when |
|---|---|---|
| `externalOrderId` | yes | not empty after trimming; at most 64 characters after trimming. The trimmed value is stored and used everywhere. |
| `countryCode` | yes | a country configured for the calling corporation (seed: DE, AU, US); exact, upper case |
| `currency` | yes | the currency of that country (EUR, AUD, USD); exact, upper case |
| `estimatedDamageAmount` | yes | a number greater than 0 with at most 2 decimal places |
| `damageType` | yes | `Water`, `Fire`, `Storm`, `Glass` or `Other`; case-sensitive |
| `incidentDate` | yes | ISO date `yyyy-MM-dd`; not in the future (UTC); not more than 3 years in the past; the date exactly 3 years ago is valid |
| `isEmergency` | no | a boolean; default `false` when missing |
| `documents` | no | at most 20 entries; each entry is `Invoice`, `CostEstimate`, `DamagePhoto` or `Other` (case-sensitive); duplicates allowed; default empty when missing |

### 3.2 Validation rules

- BL-20 [PDF] A request is invalid when any rule fails. All failing fields are returned together in one `400 Bad Request`, not only the first.
- BL-21 [PDF] Malformed JSON and wrong value types (for example a string where a number is expected) produce the same error format as rule failures.
- BL-22 [PDF] Unknown fields in the body are ignored. A `null` value counts as missing (so a required field set to `null` fails as missing; an optional one takes its default).
- BL-23 [PDF] "Not in the future" and "3 years" are evaluated against UTC today from an injected clock. `incidentDate == today` is valid; `today minus 3 years` is valid; one day earlier is invalid.
- BL-24 [APPROVED] When `countryCode` is invalid, `currency` can only be checked for format and the currency-matches-country check is skipped, so one root cause yields one error.
- BL-25 [APPROVED] `estimatedDamageAmount`: trailing zeros are accepted (`4200.500`, `4200.50` and `4200.5` are the same value); more than 2 significant decimals (`4200.505`) fails; JSON exponent notation is accepted when the value is exactly representable within the limits; values outside the numeric limits of section 12 fail validation as a field error (never a 500).
- BL-26 [APPROVED] `incidentDate` must be a JSON string in exactly `yyyy-MM-dd` (no time part, no other formats).
- BL-28 [APPROVED] Text that the database cannot store (control characters in `externalOrderId`, any string with invalid Unicode such as a lone surrogate) is a field error, never a `500`. Found by code review in Phase 4.
- BL-27 [APPROVED] Each documents entry that is `null`, not a string, or not an allowed value is reported as a field error (`documents[i]`).

## 4. Routing

- BL-30 [PDF] Rules are applied in order; the first match wins:
  1. `isEmergency` is true -> `ExpertReview`
  2. `estimatedDamageAmount` >= the threshold for the corporation and country (override if present, else the country default) -> `ExpertReview` (boundary: equal routes to expert)
  3. `damageType` is in the corporation's always-expert list -> `ExpertReview`
  4. `DamagePhoto` present AND at least one of `Invoice` or `CostEstimate` present -> `AutomaticReview`
  5. otherwise -> `ManualReview`
- BL-31 [PDF] For `ManualReview` the result lists what is missing: `DamagePhoto`, `InvoiceOrCostEstimate`, or both. When both are missing, `DamagePhoto` comes first. For the other routes the list is empty (even if documents are absent).
- BL-32 [PDF] The result also names the rule that decided the route: `routingReason`.
- BL-33 [DEFINED] `routingReason` values: `Emergency` (rule 1), `AmountAtOrAboveThreshold` (2), `DamageTypeRequiresExpert` (3), `RequiredDocumentsPresent` (4), `RequiredDocumentsMissing` (5), `LateDocumentsCompleted` (BL-62).
- BL-34 [PDF] `missingDocuments` values are exactly `DamagePhoto` and `InvoiceOrCostEstimate`.

## 5. Idempotency and concurrency

- BL-40 [PDF] Submitting the same `externalOrderId` again for the same corporation never creates another assessment request.
  - Equivalent data -> `200 OK` with the original request.
  - Different data -> `409 Conflict`, problem details naming the conflicting `externalOrderId`.
- BL-41 [PDF] Two submissions are equivalent when all fields match after normalisation:
  - `externalOrderId` compared after trimming, case-sensitive.
  - `documents`: order and duplicates make no difference (`["Invoice"]` equals `["Invoice","Invoice"]`); compared as a set.
  - Amount compared numerically (`4200.5` equals `4200.50`).
  - Defaults are applied before comparing (missing `isEmergency` equals `false`; missing `documents` equals `[]`). [APPROVED]
- BL-42 [PDF] The comparison is against the data originally submitted, not the current state. A request that later received documents or changed status still answers an identical resubmission with `200`. (So the original document set must be stored separately from the current list.)
- BL-43 [PDF] The `200` response returns the request as it is now: same `id` and `createdAtUtc` as the original, current `ETag`. The route is not recomputed.
- BL-44 [PDF] Validation runs first: a resubmission that no longer passes validation (for example a country removed since) gets `400`, not `200`.
- BL-45 [PDF] With many identical requests at the same moment, exactly one is answered `201 Created`, all others `200 OK`, and exactly one row exists. This holds across several API instances on one database, so an in-process lock is not enough.

## 6. Lifecycle

- BL-50 [PDF] Initial status: `AwaitingDocuments` when the route is `ManualReview`, otherwise `Open`.
- BL-51 [PDF] Only these transitions exist; any other attempt returns `409 Conflict`:

| From | Trigger | To |
|---|---|---|
| AwaitingDocuments | documents added, something still missing | AwaitingDocuments |
| AwaitingDocuments | documents added, nothing missing | Open, and the route becomes `AutomaticReview` |
| Open | `Start` | InReview |
| InReview | `Complete` | Completed |
| AwaitingDocuments, Open, InReview | `Cancel` | Cancelled |

- BL-52 [PDF] `Completed` and `Cancelled` are terminal.
- BL-53 [PDF] "Nothing missing" uses the same test as routing rule 4 over **all** documents the request holds (original plus added).

### 6.1 Adding documents

Endpoint: `POST /api/assessment-requests/{id}/documents` with `{ "documents": [...] }`.

- BL-60 [PDF] Entries follow the same rules as at intake (allowed values, case-sensitive, duplicates allowed). The request never holds more than 20 entries in total, counting duplicates.
- BL-61 [PDF] In `Open` and `InReview` the documents are stored without changing the route. In `Completed` and `Cancelled` the call returns `409`.
- BL-62 [PDF] When late documents complete a `ManualReview` request (AwaitingDocuments, nothing missing), routing rules 1-3 are not evaluated again; the route goes straight to `AutomaticReview` with a new `routingReason` (`LateDocumentsCompleted`, BL-33).
- BL-63 [APPROVED] Exceeding 20 in total is a validation failure (`400`), not a conflict, because the "invalid body" check precedes the status check (section 10.1). An empty or missing `documents` array is a validation failure (`400`).
- BL-64 [APPROVED] Documents added in `AwaitingDocuments` are appended in the order given; `missingDocuments` is recomputed; an `AwaitingDocuments` request that still lacks something stays there and its `missingDocuments` shrinks accordingly.

### 6.2 Transitions

Endpoint: `POST /api/assessment-requests/{id}/transitions` with `{ "action": "Start" | "Complete" | "Cancel" }`.

- BL-65 [PDF] Any other `action` value is `400`.
- BL-66 [PDF] A transition not allowed in the current status is `409`, problem details naming the current status and the attempted trigger.
- BL-67 [PDF] Both endpoints return `200 OK` with the updated request and its new `ETag`.

### 6.3 Optimistic concurrency

- BL-70 [PDF] Every representation of a request carries a version as `ETag`. A changing call must send it in `If-Match`. Missing -> `428 Precondition Required`; stale -> `412 Precondition Failed`.
- BL-71 [PDF] Two callers changing the same request at once must never both succeed on the same version.
- BL-72 [DEFINED] The ETag is the quoted integer version (for example `"3"`); every change, including adding documents, increments it. [APPROVED] `If-Match` must equal that quoted value exactly; anything else (including a malformed or `*` value) is treated as stale (`412`).

## 7. Audit history

- BL-75 [PDF] Every change appends an entry: time, trigger, status before and after, route before and after. Creating the request is the first entry (no "before" values).
- BL-76 [PDF] `GET /api/assessment-requests/{id}/history` returns the entries oldest first. History is never updated or deleted.
- BL-77 [DEFINED] Trigger names: `Created`, `DocumentsAdded`, `Started`, `Completed`, `Cancelled`. A document addition that completes a request is a `DocumentsAdded` entry whose before/after show the status and route change.
- BL-78 [APPROVED] Every successful state-changing call writes exactly one entry (including document additions that change nothing but the document list).
- BL-79 [APPROVED] **Ordering is by request version, not by time.** Each entry stores the request `version` after the change (creation = 1, increments by 1 per change); `(requestId, version)` is unique; "oldest first" means ascending `version`. The time is informational (two entries may carry the same or skewed timestamps). The history response includes `version`.
- BL-79a [APPROVED] The database rejects any UPDATE or DELETE on history rows (trigger created by the migration).

## 8. Reading

- BL-80 [PDF] `GET /api/assessment-requests/{id}` returns one request with current status, route, documents and `ETag`.
- BL-81 [PDF] `GET /api/assessment-requests` lists the calling corporation's requests, newest first, paginated, and stays correct while new requests arrive, including requests created at the same moment: no item skipped, none returned twice.

| Parameter | Meaning |
|---|---|
| `status`, `route`, `countryCode` | optional exact-match filters |
| `createdFrom` | optional ISO 8601 UTC time, included |
| `createdTo` | optional ISO 8601 UTC time, excluded |
| `pageSize` | optional, default 50, at most 100; larger is `400` |
| `cursor` | optional, opaque, taken from the previous page |

- BL-82 [PDF] Response: `{ "items": [...], "nextCursor": "..." }`, `nextCursor` is `null` on the last page. An invalid filter value or cursor is `400` in the standard error format.
- BL-83 [APPROVED] Filter validity: `status`/`route` must be a defined enum value (exact case); `countryCode` must be two upper-case letters (an unknown but well-formed code returns an empty list); times must parse as ISO 8601 with `Z` or an offset (normalised to UTC); `pageSize` must be a whole number from 1 to 100 (below 1 or above 100 is `400`, not clamped). Every supported parameter follows the same gate before its own format check: it may appear **at most once** and must **not be empty**; `status=`, a bare `status` and `status=Open&status=Open` are each `400`, even when every value is valid (an empty or repeated value would otherwise hide a client bug behind a result that looks right). All failing parameters are reported together in one `invalid_filter` response, one entry per parameter (field = parameter name). Parameter names are case-insensitive (ASP.NET Core); unsupported parameters are ignored. [APPROVED 2026-12-13, Prompt 26]

## 9. Notifications (webhooks)

- BL-90 [PDF] Creating a request and every status change produces an event with a unique id, the request id, the event type and the time. Adding documents without a status change produces no event. (A document addition that changes status, AwaitingDocuments -> Open, does.)
- BL-91 [PDF] The event is stored in the same database transaction as the change that caused it.
- BL-92 [PDF] A background worker delivers it with an HTTP POST to the corporation's webhook URL. The body carries the event id so receivers can ignore duplicates.
- BL-93 [PDF] Delivery is at-least-once. Any non-2xx answer, timeout or connection error is a failed attempt. Failed deliveries are retried with increasing delays. After 5 failed attempts in total the event is marked `Failed` and kept.
- BL-93a [APPROVED] **What counts as an attempt:** only a delivery that ended in failure and whose result was recorded. Claiming or leasing an event is not an attempt, and neither is a lease that expires after a crash.
- BL-94 [PDF] A corporation without a webhook URL has its events marked `NotApplicable`; they are not retried.
- BL-95 [PDF] No event is lost if the process stops between the commit and the delivery.
- BL-96 [PDF] One unreachable or slow webhook must not delay other corporations' events.
- BL-97 [PDF] The README states whether events for the same request arrive in order and what happens when two worker instances run at once.
- BL-98 [DEFINED] Event types: `AssessmentRequestCreated`, `AssessmentRequestStatusChanged`. Payload: `eventId`, `requestId`, `type`, `occurredAtUtc`, `sequence` (request version after the change). Backoff 5 s, 30 s, 2 min, 10 min between attempts 1-5 (configurable); per-attempt timeout 5 s. No ordering guarantee between events of one request; `sequence` lets receivers order them.
- BL-99 [PDF] A small fake receiver (compose or tests) shows it working.
- BL-100 [APPROVED] **Safe lease recovery.** A worker claims an event with a lease (token + expiry, 30 s). If the worker dies, the lease expires and the event is claimed again without consuming an attempt; duplicates are possible (delivery is **at-least-once, never exactly-once**) and receivers dedupe on `eventId`. **The configuration must keep `LeaseDuration` at least `AttemptTimeout` plus a safety margin of 5 s; otherwise the start fails** (a lease must not end while a send is still running). A result may only be written by the holder of the current lease token; a late result from an expired lease is discarded.
- BL-101 [APPROVED] **Tenant-independent delivery.** Claiming and delivery are per corporation: no corporation's events wait behind another's, a slow or dead webhook can use at most 2 concurrent deliveries (global cap 16), and a retry schedule of one corporation never delays another. The webhook URL is read at delivery time; none means `NotApplicable`.
- BL-102 [APPROVED] **Delivery logging.** Every delivery outcome is one structured log line with ids only (`EventId`, `RequestId`, `CorporationId`, `EventType`) and, where relevant, the attempt number: delivered (Information), no webhook URL (Information), failed with a retry scheduled (Warning: attempt, maximum, delay, short reason), failed permanently after the last attempt (Error), lease recovered because an earlier holder never recorded a result (Warning), result discarded because the lease now belongs to another worker (Warning). The reason is one of `HTTP <code>`, `timeout`, `connection error: <kind>`, `invalid webhook URL`. The log never contains the webhook URL or its host, the payload, exception text or API keys. Background work has no request, so these lines carry no correlation id; the event id is the correlation key.

## 10. Responses and errors

| Situation | Status | Body |
|---|---|---|
| New request created | 201 Created | the request, with `Location` and `ETag` headers |
| Same `externalOrderId`, equivalent data | 200 OK | original request, same `id` and `createdAtUtc`, current `ETag` |
| Same `externalOrderId`, different data | 409 Conflict | problem details naming the conflicting `externalOrderId` |
| Validation failure, malformed JSON, wrong types | 400 Bad Request | problem details listing every failing field with a message |
| Missing or unknown API key | 401 Unauthorized | problem details |
| Request body larger than 64 KiB | 413 Payload Too Large | problem details (`payload_too_large`) |
| Unknown id, or another corporation's request | 404 Not Found | problem details |
| Transition or documents not allowed in this status | 409 Conflict | problem details naming current status and attempted trigger |
| `If-Match` missing | 428 Precondition Required | problem details |
| `If-Match` stale | 412 Precondition Failed | problem details |

- BL-86 [PDF] Success body fields: `id`, `externalOrderId`, `status`, `route`, `routingReason`, `missingDocuments`, `documents`, `createdAtUtc` (UTC, ISO 8601), `updatedAtUtc`. Example: `{"id":"65bc9aad-...","externalOrderId":"ORD-2026-001","status":"Open","route":"AutomaticReview","routingReason":"RequiredDocumentsPresent","missingDocuments":[],"documents":["CostEstimate","DamagePhoto"],"createdAtUtc":"2026-12-01T12:00:00Z","updatedAtUtc":"2026-12-01T12:00:00Z"}`.
- BL-87 [PDF] All errors use problem details (RFC 9457) and carry a stable, machine-readable error code in addition to the human-readable message.
- BL-88 [DEFINED] Error codes: `invalid_json`, `validation_failed`, `unauthorized`, `not_found`, `external_order_id_conflict`, `invalid_transition`, `documents_not_allowed`, `precondition_required`, `precondition_failed`, `invalid_filter`, `payload_too_large`. `internal_error` (500, unexpected failure, no internal details) and `error` (fallback for any other framework status such as 405 or 415) are [APPROVED] additions (2026-12-13); every known case keeps its specific code. Body problems of any kind (limits, empty `documents`, unknown `action`) use `validation_failed`; query-string problems use `invalid_filter`.

### 10.1 Order of checks (when more than one rule applies, answer with the first)

1. Intake: `401`, then `400`, then the idempotency answer (`201`, `200` or `409`).
2. Calls on an existing request: `401`, then `404` (only within the caller's corporation), then `428`, then `412`, then `400` for an invalid body, then `409` for a status that does not allow the change.
3. BL-89 [APPROVED] On the two change endpoints the body size limit (`413`, 64 KiB) is checked after `401`, `404`, `428` and `412` and before the body checks (`400`) and the status check (`409`). The body is read only then, bounded, and never buffered beyond the limit. (Intake has no existing request and answers `413` first.)

## 11. Derived calculations (reference)

- `missingDocuments(documents)`: `[DamagePhoto]` if no `DamagePhoto`; plus `InvoiceOrCostEstimate` if neither `Invoice` nor `CostEstimate`; order `DamagePhoto` first. Used for the initial ManualReview result (BL-31) and for re-checking late documents (BL-53).
- `threshold(corporation, country)`: override if present, else the country default.
- `equivalent(a, b)`: BL-41.

## 12. Numeric and size limits

| What | Limit | Notes |
|---|---|---|
| `externalOrderId` | 1 to 64 characters after trimming | stored trimmed; column `varchar(64)` |
| `estimatedDamageAmount` | 0.01 to 9 999 999 999 999 999.99 | `numeric(18,2)`; scale at most 2; trailing zeros accepted (BL-25); `decimal`, never floating point |
| Threshold values | same `numeric(18,2)` | in the country's currency |
| `documents` | at most 20 entries in total per request, duplicates counted | per intake and per request over its lifetime (BL-60) |
| `incidentDate` | today (UTC) down to today minus 3 years, both inclusive | injected clock |
| `pageSize` | 1 to 100, default 50 | larger or smaller is `400` |
| Request `version` / ETag | `int32`, starts at 1, +1 per change | overflow is not reachable in practice |
| Request body | at most 64 KiB | larger is `413` `payload_too_large` (BL-87/88) |
| Webhook delivery | 5 failed attempts, 5 s timeout per attempt, lease 30 s, backoff 5 s / 30 s / 2 min / 10 min, one event claimed per delivery slot, 2 concurrent per corporation, 16 in total | BL-93, BL-100, BL-101; configurable |
