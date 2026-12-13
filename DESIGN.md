# Design Specification

## Service boundary
`CourseOffering` owns enrollment state and invariants for one offering. `CourseEnrollmentService` is an application facade over `ICourseOfferingRepository`; `CourseEnrollmentHandlers` and `CourseEnrollmentEndpoints` form the HTTP adapter for ASP.NET Core Minimal API. `IWaitlistPromotionPolicy` isolates FIFO promotion behavior and `IEnrollmentIdentifierNormalizer` isolates learner-ID normalization.

## Data and API
The v1 HTTP routes use the `/api/v1` URL prefix:
- `POST /api/v1/enrollments`: learner ID plus prerequisite status.
- `DELETE /api/v1/enrollments/{learnerId}`: drop an active enrollment.
- `PATCH /api/v1/waitlist/{learnerId}/prerequisite`: update the current eligibility flag for a waiting learner.
- `GET /api/v1/course`: read a consistent snapshot.

Liveness and readiness remain unversioned at `/health/live` and `/health/ready` for operational probes. The `/api/v1` endpoint group uses an in-process fixed-window rate limit of 60 requests per remote IP per minute; health probes are excluded. Structured operation logs include outcome/status and seat counts but exclude learner identifiers and request payloads. A global exception handler logs unhandled errors and emits a generic RFC 7807 problem response with HTTP 500 and a trace ID; implementation details are not returned to callers.

The aggregate uses an enrolled dictionary, a FIFO linked list, and a lifetime seen-ID set. IDs are trimmed and compared case-insensitively. `IWaitlistPromotionPolicy` isolates the FIFO strategy and `ICourseOfferingRepository` keeps aggregate retrieval replaceable.

## Invariants
1. Enrolled count never exceeds capacity.
2. A learner ID can be accepted at most once for the offering's lifetime.
3. A learner has at most one active record, enrolled or waitlisted.
4. Only prerequisite-satisfied learners are initially accepted.
5. Promotion adds one eligible waitlisted learner and removes exactly that queue node.

## Waitlist rule
The queue is traversed from the head when a seat opens. Ineligible entries are retained in place and skipped; the first eligible entry is promoted. If no eligible entry exists, the seat remains vacant. Eligibility is rechecked at promotion time. If a waiting learner becomes eligible while a seat is already open, the eligibility update immediately invokes the same promotion rule.

## Concurrency and persistence
A single private monitor lock serializes all state transitions and snapshots. This gives process-local atomicity. It is not a distributed lock and is not durable. Request cancellation tokens are checked before synchronous operations begin; once a state transition enters the lock, it completes atomically rather than leaving partial changes. A database-backed version should make the seat check, uniqueness check, queue selection, promotion, and drop one transaction, with a unique constraint for `(offering_id, learner_id)` and a concurrency strategy appropriate to the database.

## Tradeoffs
Lifetime uniqueness is interpreted strictly: a dropped learner cannot enroll again in the same offering. Initial prerequisite failure does not create a queue record. The prerequisite-update endpoint models a correction from an authoritative external system so the ineligible-skip rule is observable and testable without building an integration.
