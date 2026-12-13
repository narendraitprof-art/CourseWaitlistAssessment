# AI Prompt and Use Record

## Engineering activity
AI assistance was used to decompose the bounded assessment, propose a small service boundary, draft the in-memory implementation and focused tests, and review edge cases. The candidate must independently inspect the code and run the commands below in an environment with the .NET 8 SDK before submission.

## Prompts used

1. **Task decomposition and design**
   - Prompt summary: "Design a minimal ASP.NET Core course-offering enrollment, drop, and FIFO waitlist service. State assumptions, invariants, concurrency approach, and tests. Do not add a frontend or database."
   - AI response summary: suggested a single service boundary, in-memory state, explicit prerequisite and FIFO policy, and focused tests.
   - Decision: **Accepted with edits.** The implementation uses a single lock and in-memory data structures. The policy was made explicit: initially ineligible learners are rejected; queued learners whose eligibility later changes are retained but skipped during promotion.
   - Informed: `DESIGN.md`, `CourseEnrollmentService.cs`, and `README.md`.

2. **Implementation and test drafting**
   - Prompt summary: "Create a .NET 8 minimal API and xUnit tests for enrollment, duplicate prevention, drop, FIFO promotion, prerequisite handling, invalid drops, and concurrent duplicate requests."
   - AI response summary: drafted service methods, HTTP endpoints, and test cases.
   - Decision: **Edited.** Added lifetime duplicate prevention after drop, case-insensitive normalized IDs, a prerequisite correction endpoint to make the skip policy testable, and a lock around all service state access.
   - Informed: `Program.cs`, `EnrollmentModels.cs`, `CourseEnrollmentService.cs`, and `CourseEnrollmentServiceTests.cs`.

3. **Independent edge-case review**
   - Prompt summary: "Review the proposed waitlist state machine for over-capacity, duplicate, repeated-drop, ineligible-head, and concurrent-enrollment defects."
   - AI response summary: emphasized that the capacity check and state mutation must be atomic, duplicate checks must include waitlisted learners, and ineligible queue entries must follow one documented policy.
   - Decision: **Accepted.** All service operations and snapshots use the same lock; tests assert duplicate and ineligible-skip behavior.
   - Informed: service implementation and tests.

## Verification evidence and honesty note

- Focused tests are included in `tests/CourseWaitlist.Tests/CourseEnrollmentServiceTests.cs`, including a 40-way concurrent duplicate-enrollment test.
- Intended and executed verification command: `dotnet test CourseWaitlistAssessment.sln`.
- Executed verification: API project build succeeded; solution build succeeded; all 12 focused xUnit tests passed and 0 failed in Visual Studio Test Explorer.
- AI-assisted architecture changes were reviewed by rebuilding and running the full focused test project after each major edit.
- The final implementation is an AI-assisted draft that was independently compiled and tested in the current .NET 8 environment.

## Later architecture prompts

1. **SOLID and design patterns**
   - Prompt summary: "Use SOLID principles, dependency injection, and design patterns."
   - Response summary: introduced `CourseOffering`, repository and policy interfaces, strategy, repository, and application-facade implementations, plus ASP.NET Core DI registration.
   - Decision: **Accepted with compatibility edits.** Existing direct `CourseEnrollmentService(courseId, capacity)` construction was retained for assessment tests.
   - Informed: `CourseOffering.cs`, `InMemoryCourseOfferingRepository.cs`, `EarliestEligibleWaitlistPromotionPolicy.cs`, and `CourseWaitlistServiceCollectionExtensions.cs`.

2. **Minimal API routing and validation**
   - Prompt summary: "Add routing for each endpoint with validations."
   - Response summary: separated named routes, response metadata, and centralized field and route validation.
   - Decision: **Accepted and corrected.** Validation dictionary types were changed to `IDictionary<string, string[]>` for ASP.NET Core compatibility.
   - Informed: `CourseEnrollmentEndpoints.cs`, `CourseEnrollmentHandlers.cs`, `EndpointValidation.cs`, and `EnrollmentModels.cs`.

4. **Caching, health, and scalability**
   - Prompt summary: "Add caching, health checks, and scalability where required."
   - Response summary: proposed health checks and cautioned against caching mutable in-memory course snapshots; identified shared persistence and distributed locking as the scaling requirement.
   - Decision: **Partially accepted and hardened.** Added liveness/readiness endpoints and a readiness invariant check. Rejected caching because stale availability risk would exceed its benefit. Rejected horizontal scaling of the current in-memory repository without a shared, transactional store.
   - Informed: `Program.cs`, `CourseWaitlistServiceCollectionExtensions.cs`, `CourseOfferingHealthCheck.cs`, and `README.md`.

5. **Cancellation and API versioning**
   - Prompt summary: "Add cancellation tokens and API versioning."
   - Response summary: used ASP.NET Core request-aborted cancellation tokens at the route and service boundaries, and a `/api/v1` URL segment to version the feature routes without introducing an extra package.
   - Decision: **Accepted.** Cancellation is checked before each synchronous operation; state transitions that have entered the offering lock complete atomically. Operational health probes remain unversioned.
   - Informed: `CourseEnrollmentHandlers.cs`, `ICourseEnrollmentService.cs`, `CourseEnrollmentService.cs`, `CourseEnrollmentEndpoints.cs`, `CourseOfferingHealthCheck.cs`, `README.md`, and `DESIGN.md`.

6. **Rate limiting and structured logging**
   - Prompt summary: "Add API rate limiting and structured logging."
   - Response summary: used ASP.NET Core's built-in fixed-window limiter partitioned by remote IP, and structured outcome logs that omit learner identifiers and request payloads.
   - Decision: **Accepted with bounded defaults.** Applied a 60-request/minute policy only to versioned feature routes; left health probes unthrottled and documented proxy-forwarding considerations.
   - Informed: `Program.cs`, `CourseEnrollmentEndpoints.cs`, `CourseEnrollmentHandlers.cs`, `README.md`, and `DESIGN.md`.

3. **Architecture quality and documentation**
   - Prompt summary: "Do not keep all endpoints in Program.cs; apply best-practice architecture standards and add comments to each method and endpoint."
   - Response summary: moved startup dependencies and route registration into a composition root, route module, handler layer, and DI extension; added XML comments and route comments.
   - Decision: **Accepted.** The final structure keeps `Program.cs` focused on startup while preserving a lightweight Minimal API.
   - Informed: `Program.cs`, `CourseEnrollmentEndpoints.cs`, `CourseEnrollmentHandlers.cs`, `CourseWaitlistServiceCollectionExtensions.cs`, and public source classes/interfaces.
