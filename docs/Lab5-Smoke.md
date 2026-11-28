# Lab 5 verification on 2026-11-28

The original project built with zero warnings and zero errors. The existing xUnit suite passed all 16 tests.

The API started independently on port 5086 with a deliberately unreachable database port. GET /openapi/v1.json returned the 16 operation IDs API-01 through API-16.

| Request | Observed HTTP result | Response code field |
| --- | --- | --- |
| GET /api/v1/equipment | 500 | server_error |
| GET /api/v1/equipment?available=maybe | 400 | invalid_request |
| GET /api/v1/equipment/no-such-id | 404 | not_found |
| GET /api/v1/missing-route | 404 | not_found |
| DELETE /api/v1/equipment | 405 | method_not_allowed |
| GET /api/v1/equipment after stopping the host | No HTTP response | Not applicable |

The 500 body was {"code":"server_error","message":"The server could not complete the request. Refresh before retrying."}. This is partial evidence for T01 and T08. The controlled PostgreSQL dataset, restart checks and desktop walkthrough require separate evidence.
