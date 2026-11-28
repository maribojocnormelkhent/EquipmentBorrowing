# Laboratory Activity 6

ITSD 81 Desktop Application Development

Automated Verification and Regression Testing of an API-Driven Desktop Application

This submission continues the Campus Equipment Borrowing System from Labs 1–5. It uses the authentic annotated `lab5-submitted` tag at commit `62a248a5e97fa83b6102b08261baaf5b308680c4`. The tag was recovered from the earlier clean local checkout and imported into this repository with its original commit ancestry. The final revision is identified by `lab6-submitted`.

- [Requirements, rubric and submission checklist](requirements.md)
- [Use case and API traceability](traceability.md)
- [Execution record](execution.md)
- [Defect diagnosis, correction and retest](defects.md)
- [Manual acceptance evidence](manual.md)
- [Fixed fixtures](lab6-fixture.sql)
- [Full handout extraction](ITSD81_Lab6_Handout.txt)
- [Full test suite and template extraction](ITSD81_Lab6_Test_Cases_and_Templates.txt)

## Run the regression suite

Use the .NET 10 SDK and a disposable PostgreSQL server (verified with PostgreSQL 18). Set `LAB6_POSTGRES` in the test terminal to a connection string pointing at the `postgres` maintenance database with a role allowed to create databases and install the bundled trusted `citext` extension. Enter credentials locally and keep them out of source and evidence.

From the solution folder:

```powershell
$env:LAB6_POSTGRES = Read-Host 'Disposable PostgreSQL connection string'
dotnet test EquipmentBorrowing.sln -c Release --logger 'trx;LogFileName=lab6.trx' --results-directory ./TestResults
```

Connection format: `Host=127.0.0.1;Port=5432;Database=postgres;Username=<test role>;Password=<local password>`. Remove the variable from the test terminal when done. To run only the Lab 6 tests add `--filter FullyQualifiedName~Lab6Scenarios`. The older xUnit tests can be run with `--filter FullyQualifiedName!~Lab6Scenarios`.

Each PostgreSQL scenario or theory row creates its own randomly named `lab6_<guid>` database, applies the actual EF migrations and seeds S1–S4 and E1–E7. It starts the compiled API as a separate Kestrel process on a random loopback port and resolves fixture IDs over HTTP. Successful and exceptional completion both trigger cleanup. Create permission is exercised only for generated database names. Independent readbacks use non-pooled connections and fresh EF contexts. The fixed API calendar date D is 2026-11-28 and D+2 is 2026-11-30. The normal API uses the host's local calendar. The tests use JSON contract types and explicitly check expected status codes, values and persistence.

E04 uses the existing post-first-item fault with a PostgreSQL AFTER INSERT trigger and nontransactional sequence. The sequence proves the insert reached PostgreSQL and independent row snapshots prove rollback. E07a uses a transport double to model connection refusal. E07b uses the real API and PostgreSQL with the post-write fault. E07c deliberately suppresses the real HTTP acknowledgement after a successful commit to model a client unable to know the outcome. The double proves client messaging and the retry count. Fresh PostgreSQL reads prove the actual committed branch of that simulated scenario. The test does not interrupt PostgreSQL's own COMMIT network exchange. E08 stops and launches a new API process against the same generated database and compares HTTP and fresh database state.

## Repeat the desktop checks

Use a fresh disposable `lab6_<32 lowercase hex digits>` database. Create it with psql or pgAdmin, then set `ConnectionStrings__EquipmentBorrowing` to that database. From the solution folder, run the following against the manual database. Adjust the psql host and port if your test server uses different values. Let psql prompt for its password.

```powershell
dotnet run --project src/EquipmentBorrowing.Api --no-launch-profile -- --migrate
$testRole = Read-Host 'PostgreSQL test role'
$manualDatabase = Read-Host 'Disposable lab6_<guid> database name'
psql -h 127.0.0.1 -U $testRole -d $manualDatabase -v ON_ERROR_STOP=1 -f docs/lab6/lab6-fixture.sql
```

Set the variables below in the API terminal and start the API.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Lab6'
$env:Lab6__Date = '2026-11-28'
$env:Lab6__BorrowingReadDelayMs = '12000'
dotnet run --project src/EquipmentBorrowing.Api --no-launch-profile -- --urls http://127.0.0.1:5085
```

In another terminal set `EQUIPMENT_BORROWING_API_URL=http://127.0.0.1:5085` and run `dotnet run --project src/EquipmentBorrowing.Desktop`. Use Borrowing Records and check loading, input and navigation during the delayed GET. Stop the API, search again and note the error. Restore the API without the delay and refresh. Before launching the desktop for the independence check, fetch `/api/v1/equipment` and `/openapi/v1.json` with a separate HTTP client. With the desktop open, send one equipment update through the API, refresh Manage Equipment, and compare the change with an independent PostgreSQL read.

## Submission metadata

Include your full name and student ID in the private submission comment. For a confirmed pair, include both partners’ full names and student IDs and submit individually. The source ZIP is accompanied by a Git bundle containing the earlier history and both revision tags. To restore that history from the bundle, use `git clone EquipmentBorrowing-Lab6.bundle EquipmentBorrowing-Lab6` and `git -C EquipmentBorrowing-Lab6 log --oneline lab5-submitted..lab6-submitted`.
