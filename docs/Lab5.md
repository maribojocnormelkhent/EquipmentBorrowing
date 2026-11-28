# Lab 5 API integration

The local Lab 4 baseline is `014eb430d84a762cbb283304473594ba73366398`, the GitHub-tracking revision containing the Lab 4 verification evidence. Confirm this hash against the actual submission record. The prior revision is available in Git history. The final Lab 5 commit and `lab5-submitted` tag are pending acceptance evidence.

Lab 4's Avalonia app opened an EF Core scope for each operation. Avalonia now calls `EquipmentApiClient` asynchronously. The API binds and validates wire DTOs, obtains application services and PostgreSQL repositories from a request-scoped container, and returns JSON. Existing EF migrations, domain records, foreign keys, unique indexes and the multi-item transaction remain in use. The desktop project references the contracts, application data types and domain classes and has no Infrastructure reference.

## Run locally

Use .NET 10, PostgreSQL and PowerShell from the repository root. Create an empty database named `equipment_borrowing_lab5` for acceptance work. Enter the local connection string privately. These environment settings apply to the current terminal only.

```powershell
$env:ConnectionStrings__EquipmentBorrowing = Read-Host 'Local PostgreSQL connection string'
dotnet run --project src/EquipmentBorrowing.Api -- --migrate
psql -h localhost -U postgres -d equipment_borrowing_lab5 -v ON_ERROR_STOP=1 -f docs/lab5-reset.sql
dotnet run --project src/EquipmentBorrowing.Api -- --urls http://localhost:5085
```

Use a connection string such as `Host=localhost;Port=5432;Database=equipment_borrowing_lab5;Username=postgres;Password=<your local password>`. Run the desktop separately in a second terminal.

```powershell
$env:EQUIPMENT_BORROWING_API_URL = 'http://localhost:5085'
dotnet run --project src/EquipmentBorrowing.Desktop
```

The desktop defaults to the same URL, with `/api/v1/` appended by the client. Fetch the machine-readable contract from `http://localhost:5085/openapi/v1.json`. For an independent read, use `curl.exe -i http://localhost:5085/api/v1/equipment?available=true`. Use IDs returned by the API. Dates use the API host's local calendar and `YYYY-MM-DD`. Set the PostgreSQL session timezone to the same calendar timezone when running the seed script. Record the server date and use a checkout due date two days after it.

Reset the disposable dataset before each handout case, except where a case calls for preserving state across restart. Use psql in a separate session before and after mutations to capture `TABLE "Students";`, `TABLE "Equipment";` and `TABLE "Borrowings";` as relevant. For the T05 fault subcase, stop the API, set `$env:EQUIPMENT_BORROWING_FAULT_POINT = 'checkout-after-first-item'`, restart it against the disposable database, issue the batch request, and capture its HTTP response and fresh SQL reads. Remove the environment variable and restart the API before retesting.

## Traceability

Endpoint handlers are in `ApiEndpoints.Map`. The desktop paths below are methods of `EquipmentApiClient`. Test evidence is tracked in the execution record below.

| Lab 4 use case | Rules | API | Desktop path | Evidence |
| --- | --- | --- | --- | --- |
| UC-01 | BR-05–07,10,18–19 | 01 | EquipmentAsync | T01, T07 |
| UC-02 | BR-10,18–19 | 01 | EquipmentAsync | T01, T07 |
| UC-03 | BR-08–11,14–16,18–19 | 10,13 | BorrowAsync | T04, T07 |
| UC-04 | BR-14,18–19 | 14 | GetActiveAsync | T01, T06, T07 |
| UC-05 | BR-10,13–16,18–19 | 12,13 | ReturnAsync | T04, T07 |
| UC-06 | BR-08–12,14–16,18–19 | 11 | CheckoutAsync | T05, T07 |
| UC-07 | BR-14,18–19 | 02,03,15 | StudentsAsync, GetStudentHistoryAsync | T01, T06, T07 |
| UC-08 | BR-14,18–19 | 01,07,16 | EquipmentAsync, GetEquipmentHistoryAsync | T01, T06, T07 |
| UC-09 | BR-17–19 | 14 | SearchAsync | T06, T07 |
| UC-12 | BR-01–02,16,18–19 | 04 | RegisterAsync | T02, T07 |
| UC-13 | BR-01–03,14,16,18–19 | 02,03,05 | StudentsAsync, UpdateAsync | T02, T07 |
| UC-14 | BR-04,08,13–14,18–19 | 02,03,06 | StudentsAsync, SetEligibilityAsync | T02, T07 |
| UC-15 | BR-05–06,10,16,18–19 | 08 | RegisterAsync | T03, T07 |
| UC-16 | BR-05–07,10,14,16,18–19 | 01,07,09 | EquipmentAsync, UpdateAsync | T03, T07 |

## Acceptance execution record

| Case | Expected | Observed and evidence |
| --- | --- | --- |
| T01 | Independent reads and all 16 OpenAPI operations | Independent HTTP reads captured. Compared the live OpenAPI document against API-01–16 for methods, routes, request and success response schemas, JSON field names, and published error status codes. See the [OpenAPI snapshot](lab5-openapi.json), [HTTP and SQL evidence](lab5-http-evidence.txt), and [smoke results](Lab5-Smoke.md). |
| T02 | Student changes, uniqueness and eligibility persist | Executed against the disposable PostgreSQL database. See [HTTP and SQL evidence](lab5-http-evidence.txt). |
| T03 | Equipment changes persist and availability stays protected | Executed against the disposable PostgreSQL database. See [HTTP and SQL evidence](lab5-http-evidence.txt). |
| T04 | Issue and return persist across restart | Executed against the disposable PostgreSQL database. See [HTTP and SQL evidence](lab5-http-evidence.txt). |
| T05 | Batch limits and rollback verified with fresh SQL reads | Executed against the disposable PostgreSQL database. See [HTTP and SQL evidence](lab5-http-evidence.txt). |
| T06 | Histories and combined search/filter/sort are correct | Executed against the disposable PostgreSQL database. See [HTTP and SQL evidence](lab5-http-evidence.txt). |
| T07 | Avalonia uses HTTP and refreshes after external changes | The Avalonia ViewModel commands registered and edited a student and equipment item, issued and returned a borrowing, and displayed the returned history. The running desktop window showed a separate HTTP update after Search. See [desktop and SQL evidence](lab5-desktop-evidence.txt). |
| T08 | Transport failure differs from safe HTTP 500 and recovery works | The running desktop showed the connection error with the API stopped, a distinct HTTP 500 with the invalid database endpoint, and persisted records after recovery. See [desktop evidence](lab5-desktop-evidence.txt), [wire checks](Lab5-Smoke.md), and [PostgreSQL restart checks](lab5-http-evidence.txt). |

The 2026-11-28 run used a server calendar of 2026-11-28 and a checkout due date of 2026-11-30. The build had zero warnings and errors and all 16 existing unit tests passed. The HTTP log contains the T05 injected 500 and identical PostgreSQL snapshots before and after the attempt. To repeat the scripted HTTP cases, run `./docs/lab5-http-checks.ps1` in PowerShell 7 with psql on PATH and your disposable database selected through the PostgreSQL client environment. Use the `-Fault` switch only while the fault seam is enabled.

For each run, record the date, server date, resolved IDs, request/response, fresh SQL results, diagnosis, fix and retest. The recorded Lab 4 revision is verifiable from Git history. Confirmation that it matches the Classroom submission remains pending before recording the final baseline and pushing the submission tag.
