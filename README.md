# Course Waitlist Assessment

Focused AI-Assisted Engineering Assessment: Course Waitlist

A bounded ASP.NET Core 8 Minimal API implementing enrollment, dropping, and FIFO waitlist promotion for one course offering. It uses a SOLID-oriented in-memory architecture and xUnit tests. No frontend, database, authentication, or course catalog is included.

## Assumptions and policy

- One process owns one offering (`COURSE-101`), with capacity `2` configured in `Program.cs`.
- A learner must satisfy the single prerequisite (`PrerequisiteSatisfied == true`) before an enrollment request can be accepted. An ineligible initial request is rejected and is not added to the waitlist.
- A learner may create at most one enrollment/waitlist record during this offering's lifetime. Dropping does not erase that history, so the learner cannot re-enroll in the same offering.
- Waitlist entries are FIFO by accepted request order.
- At promotion time, the service checks the latest prerequisite status. If an entry is ineligible, it remains in its original queue position and is skipped. The earliest eligible entry after it is promoted. If no entry is eligible, the seat remains open.
- `PATCH /waitlist/{learnerId}/prerequisite` represents an authoritative prerequisite-status correction from an upstream academic record. It allows the skip policy to be exercised and a waiting learner to become eligible later.
- Learner IDs are trimmed and compared case-insensitively.

## API

The supported API version is v1, exposed through the URL segment `/api/v1`. In Development, Swagger UI is available at `/swagger` and the OpenAPI document at `/swagger/v1/swagger.json`. Run the API and open the Swagger URL using the local HTTP/HTTPS origin printed by `dotnet run`.

### Enroll

`POST /api/v1/enrollments`

```json
{ "learnerId": "learner-001", "prerequisiteSatisfied": true }
```

Returns `Enrolled`, `Waitlisted`, `Duplicate`, `PrerequisiteNotMet`, or `InvalidRequest`.

### Drop

`DELETE /api/v1/enrollments/learner-001`

Only an enrolled learner can be dropped. A successful drop promotes the earliest eligible waitlisted learner, if one exists.

### Update prerequisite status for a waiting learner

`PATCH /api/v1/waitlist/learner-002/prerequisite`

```json
{ "prerequisiteSatisfied": false }
```

This endpoint only updates a learner who is currently waitlisted. If the learner becomes eligible while a seat is already open, the service immediately runs the same FIFO promotion rule.

### Inspect state

`GET /api/v1/course`

Returns capacity, enrolled learners, available seats, and the waitlist in queue order.

### Health checks

- `GET /health/live` reports whether the process is running.
- `GET /health/ready` verifies that the course offering snapshot and capacity invariants are readable.
- Health probes are excluded from the API rate limit.

### Rate limiting and logging

- Versioned API routes allow up to 60 requests per client IP per minute using an in-process fixed window; excess requests receive HTTP 429 and a `Retry-After` header when available.
- Requests are not queued after the limit is reached. The limit is process-local and resets on restart.
- Structured application logs record operation outcomes and state counts, without logging learner IDs or request bodies.
- A global exception handler logs unhandled failures and returns a generic RFC 7807 `application/problem+json` response with HTTP 500 and a trace ID; exception details are not sent to clients.
- If deployed behind a reverse proxy, configure trusted forwarded headers before relying on client-IP partitioning; otherwise, all users may share the proxy's limit.

The Minimal API binds each handler's `CancellationToken` to the HTTP request-aborted token. The synchronous in-memory service checks cancellation before entering each operation; once a state transition starts, it runs to completion under the offering lock to preserve atomicity.

## Setup and run

Requires the .NET 8 SDK.

```bash
dotnet restore CourseWaitlistAssessment.sln
dotnet test CourseWaitlistAssessment.sln
dotnet run --project src/CourseWaitlist.Api/CourseWaitlist.Api.csproj
```

When the app starts in Development, open `https://localhost:<port>/swagger` (or the HTTP URL printed by the run command followed by `/swagger`) to explore and invoke the v1 endpoints in a browser.

The API is intentionally configured for a single local offering. Change the `capacity` value in `Program.cs` for a different local test capacity. `Program.cs` is a composition root; routes are grouped in `CourseEnrollmentEndpoints`, handlers are in `CourseEnrollmentHandlers`, and feature dependencies are registered in `CourseWaitlistServiceCollectionExtensions`.

## Design and invariants

- **Boundary:** `CourseOffering` owns state and invariants. `CourseEnrollmentService` is a thin application facade, `CourseEnrollmentHandlers` maps HTTP outcomes, and `CourseEnrollmentEndpoints` registers routes.
- **Data:** enrolled learners are held in a dictionary; waitlist entries are held in a linked list to preserve FIFO order; a set tracks all learner IDs already accepted for this offering.
- **Capacity invariant:** `0 <= enrolled count <= configured capacity`. A seat is consumed only by an enrollment or promotion.
- **Uniqueness invariant:** a normalized learner ID can be accepted at most once for the lifetime of the offering, including after a drop.
- **Waitlist invariant:** each accepted waiting learner appears once. Promotion removes exactly one eligible node and adds that learner to enrollment.
- **Promotion rule:** scan from the head; retain but skip ineligible entries; promote the first eligible entry. If none is eligible, leave the seat open.
- **Concurrency:** all service reads and state transitions use one private lock. This is sufficient for the in-process prototype and prevents duplicate concurrent enrollment or over-capacity state. It does not coordinate multiple API processes.
- **Persistence and scalability:** state is in-memory and process-local; it is intentionally bounded and can be replaced by a shared repository for horizontal scaling. A production implementation would use a database transaction and appropriate uniqueness/locking or optimistic concurrency constraints.
- **Caching:** no application cache is used because snapshots reflect mutable capacity and waitlist state. Adding cache without invalidation would risk stale availability. The `/course` snapshot is lock-consistent and should remain the source of truth unless a distributed cache is added with clear invalidation and TTL semantics.
- **Health:** liveness and readiness endpoints are included for orchestration and diagnostics; they do not add infrastructure dependencies.

## Verification coverage

The tests cover available capacity, full capacity, duplicate enrollment, FIFO promotion, prerequisite rejection, invalid/repeated drops, lifetime duplicate prevention after a drop, concurrent duplicate enrollment, eligibility updates that promote learners after an open seat appears, and safe global exception responses.

## Verification evidence

The final implementation was verified with the Visual Studio test runner and command-line build/test commands:

- API project build: `dotnet build src/CourseWaitlist.Api/CourseWaitlist.Api.csproj` - succeeded.
- Focused test project: `dotnet test tests/CourseWaitlist.Tests/CourseWaitlist.Tests.csproj` - 14 tests passed, 0 failed.
- Solution build: `dotnet build CourseWaitlistAssessment.sln` - succeeded after a clean build.

## Limitations / follow-up risks

- State is lost on restart and is not shared across instances.
- The prerequisite value in the enrollment request is trusted for this prototype. A real system must obtain it from an authoritative source, not from a caller-controlled boolean.
- The prerequisite correction endpoint is a small testable stand-in for an upstream academic-record update. It does not authenticate or authorize the caller.
- There is no idempotency key, audit log, cancellation of waitlist entries, or persistence transaction.
- HTTP error mapping is intentionally simple and may be refined to a stable production error contract.
