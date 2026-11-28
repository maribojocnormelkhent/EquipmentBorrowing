# Requirements and assessment

The handout specifies an individual or confirmed-pair submission, with each pair member submitting separately and including both full names and IDs privately or elsewhere in the submission. An individual supplies their own name and ID. Work is scheduled over exactly two weeks. Week 1 covers infrastructure, deterministic fixtures, use-case and API tests, and initial diagnosis. Week 2 covers edge cases, database integrity, manual checks, fixes, regression and evidence.

The Lab 4 use-case suite governs UC-01–09, UC-12–16 and BR-01–19. The Lab 5 reference governs API-01–16, HTTP responses and the HTTP-only desktop boundary. Lab 6 adds the requirements below. The original PDFs are the authoritative assignment instructions.

| Deliverable | Where to verify |
| --- | --- |
| Continue the cumulative repository and preserve authentic history | [Baseline and final revision](README.md) |
| Verify 14 use cases, 16 API contracts and all 22 automated objectives with meaningful, enabled xUnit assertions | [Traceability](traceability.md) and [execution](execution.md) |
| Exercise real HTTP routing, statuses and responses and check OpenAPI consistency | Real Kestrel processes, OpenAPI assertion and test output |
| Reset or isolate every scenario and subcase with S1–S4/E1–E7 and fixed D | [Setup](README.md), [fixture SQL](lab6-fixture.sql) and the test host |
| Verify PostgreSQL uniqueness, relationships, stale protection, rollback and persistence | E01–E08, independent database readbacks and API restart evidence |
| Distinguish transport failure, known server failure and unknown outcomes. Verify state before retrying | E07a–c and [execution record](execution.md) |
| Complete both manual checks with observed desktop and HTTP evidence | [Manual acceptance](manual.md) |
| Record expected and observed results, layer, evidence, fixes, retests and any open defects | [Defect record](defects.md) and [execution](execution.md) |
| Include setup, traceability, compact evidence and authentic revision references | [Submission index](README.md) |
| Supply contributor information privately | Add confirmed names and IDs in the individual submission comment |

Tests must use PostgreSQL for database and transaction claims and actual ASP.NET Core routing for HTTP claims. Test doubles are acceptable for isolated logic and controlled client transport. PostgreSQL readback must use fresh connections or contexts. A failure response alone cannot establish rollback. Stop and restart the actual API for E08, using an integration harness or supervised manual test. For execution records use Passed, Failed, Blocked or Not Run based on observed execution. Retain enabled failing assertions and disclose unresolved behavior. Docker, paid services, full UI automation, exact test count, minimum coverage percentage, a particular mocking library, new business features and a new Windows release are outside the assignment requirements.

| Rubric | Weight | Published partial credit |
| --- | ---: | --- |
| R1 Automated use-case verification | 30% | UC-01–05 10%, UC-06 4%, UC-07–09 6%, UC-12–16 10% |
| R2 API contract verification | 15% | API-01–16 HTTP contracts 12%, OpenAPI consistency 3% |
| R3 PostgreSQL integrity and transaction verification | 20% | Uniqueness and constraints 5%, limits and relations 5%, rollback 7%, stale/conflicting active item protection 3% |
| R4 Edge cases and recovery | 15% | Invalid and protocol responses 5%, transport/server failures and unknown outcomes 6%, persistence and recovery 4% |
| R5 Desktop integration and manual acceptance | 10% | Responsiveness and HTTP error handling 6%, independent API and cross-client consistency 4% |
| R6 Test quality, traceability and evidence | 10% | Repeatable independent design 4%, traceability and execution/defect/retest evidence 4%, documentation and baseline 2% |

The rubric totals 100%. An enabled test that detects an unresolved defect can earn verification credit. Application behavior is graded independently. The rubric calls for proportional credit and avoids repeated deductions for the same issue across unrelated criteria. A separate late deduction of 10 points has a zero floor. The instructor confirms the assignment scale.
