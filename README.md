# Campus Equipment Borrowing System

ITSD 81 Desktop Application Development

- Laboratory Activity 1: "From Requirements to Application Structure"
- Laboratory Activity 4: "Advanced Data-Driven Workflows and PostgreSQL Integration"

**Contributors (pair)**

- Normel Khent C. Maribojoc
- John Paul Aguilar

Repository: https://github.com/maribojocnormelkhent/EquipmentBorrowing

The application is a C#/.NET desktop program (Avalonia, CommunityToolkit.Mvvm) that lets laboratory staff register students and equipment,
issue one or several items together, return items, and review histories. Data is stored in PostgreSQL through EF Core and Npgsql.
For the current application, follow the Lab 5 setup for the API and desktop and the Lab 6 setup for regression testing.

Documents: [use-case diagram](docs/Use-Case-Diagram.md) · [use-case suite](docs/Use-Case-Suite.md) ·
[traceability matrix](docs/Traceability-Matrix.md) · [verification evidence](docs/Verification-Evidence.md) · [analysis (Lab 1)](docs/Analysis.md) · [submission checklist](docs/Submission-Checklist.md).

---

## Lab 5 — REST API and Avalonia Integration

Lab 5 moved database access behind an ASP.NET Core REST API. The Avalonia desktop calls the API asynchronously over HTTP, and the API runs the application services and PostgreSQL persistence. The lab introduced 16 API contracts under `/api/v1` and published an OpenAPI specification.

See the [Lab 5 setup and acceptance evidence](docs/Lab5.md), [OpenAPI snapshot](docs/lab5-openapi.json), and original `lab5-submitted` tag.

---

## Lab 6 — Automated Verification and Regression Testing

### 1. What changed

- Extended the xUnit suite to exercise the real ASP.NET Core API, its OpenAPI contract, and PostgreSQL. Tests start their own API processes and use disposable databases seeded with the S1–S4 and E1–E7 fixtures and a fixed calendar date.
- Verified the 14 required use cases and all 16 API contracts across the 22 automated objectives. Tested validation, borrowing limits, integrity constraints, rollback, recovery and persistence across an actual API restart.
- Corrected Borrowing Records to show the API client's error message. Fixed two test expectations exposed by the initial run, and restored the OpenAPI dependency pin from the original Lab 5 submission.

### 2. Run the regression suite

Use the .NET 10 SDK and a disposable PostgreSQL server. See the [Lab 6 setup](docs/lab6/README.md) for the connection settings and manual acceptance steps.

```powershell
$env:LAB6_POSTGRES = Read-Host 'Disposable PostgreSQL connection string'
dotnet test EquipmentBorrowing.sln -c Release
```

### 3. Submission checklist

- [x] **Source and revision history** — The cumulative solution continues from the original `lab5-submitted` tag. The verified Lab 6 implementation is tagged `lab6-submitted`.
- [x] **Use cases and API contracts** — Verified UC-01–09 and UC-12–16, API-01–16 through real HTTP, and OpenAPI consistency. [Traceability](docs/lab6/traceability.md)
- [x] **Automated objectives and regression** — All 22 objectives have enabled assertions and recorded results. The final run passed 80 of 80 xUnit tests, including 16 earlier unit tests. [Execution record](docs/lab6/execution.md)
- [x] **Repeatable setup and fixtures** — Each automated database scenario or theory row starts with isolated data using S1–S4, E1–E7 and fixed D = 2026-11-28. Credentials are supplied locally. [Setup and fixtures](docs/lab6/README.md)
- [x] **PostgreSQL integrity and recovery** — Verified uniqueness, relationships, limits, stale conflicts, rollback after a write, fresh-connection persistence and an actual API restart. Checked an unknown outcome after a simulated lost HTTP acknowledgement using an independent read. [Edge-case results](docs/lab6/execution.md#tc6-e01)
- [x] **Manual acceptance** — MA6-01 verified responsiveness and recovery after an API outage. MA6-02 verified independent API operation and that an external update appeared in Avalonia after refresh. Both passed. [Manual evidence](docs/lab6/manual.md)
- [x] **Defects, corrections and retests** — Recorded the initial failures, diagnosis, corrections and final results. [Defect log](docs/lab6/defects.md)
- [x] **Handout requirements, rubric and evidence** — Included both handout extractions, the weighted rubric, setup and execution instructions, and evidence for the automated suite and desktop checks. [Submission index](docs/lab6/README.md) · [Requirements and rubric](docs/lab6/requirements.md)
- [ ] **Individual submission** — Each partner submits the GitHub submission link and includes both partners’ full names and student IDs in the private submission comment.

---

## Part I: Laboratory Activity 4

These setup and architecture notes describe the Lab 4 baseline at `014eb43`. For the current API-driven architecture and setup, see [Lab 5 API integration](docs/Lab5.md).

### 1. Prerequisites

| Tool | Version |
|---|---|
| .NET SDK | 10.0 |
| PostgreSQL | 16 or newer (developed on 18) |
| pgAdmin 4 | optional, for inspecting data |
| Git | any recent version |
| EF Core tools | `dotnet tool install --global dotnet-ef` |

### 2. Install and create the database

1. Install PostgreSQL and remember the password you set for the `postgres` user.
2. Create an empty database (pgAdmin: right-click *Databases > Create > Database*, or run `CREATE DATABASE equipment_borrowing;`).
3. Clone the repository and restore packages:

```powershell
git clone https://github.com/maribojocnormelkhent/EquipmentBorrowing.git
cd EquipmentBorrowing
dotnet restore
```

### 3. Secret-free configuration

No password is stored in the repository. The connection string is read from **.NET user-secrets**
(key `ConnectionStrings:EquipmentBorrowing`) or from the environment variable that overrides it.

```powershell
dotnet user-secrets init --project src/EquipmentBorrowing.Desktop
dotnet user-secrets set "ConnectionStrings:EquipmentBorrowing" "Host=localhost;Port=5432;Database=equipment_borrowing;Username=postgres;Password=YOUR_PASSWORD" --project src/EquipmentBorrowing.Desktop
```

Alternative for the current PowerShell session (the environment variable wins over user-secrets, and the design-time `dotnet ef` factory reads the same variable):

```powershell
$env:ConnectionStrings__EquipmentBorrowing = "Host=localhost;Port=5432;Database=equipment_borrowing;Username=postgres;Password=YOUR_PASSWORD"
```

Never commit passwords. `*.db` files are ignored by `.gitignore`.

### 4. Apply migrations

Migrations are **not** run automatically at startup; apply them explicitly:

```powershell
dotnet ef database update --project src/EquipmentBorrowing.Infrastructure --startup-project src/EquipmentBorrowing.Desktop
```

To create a new migration after changing the model:

```powershell
dotnet ef migrations add <Name> --project src/EquipmentBorrowing.Infrastructure --startup-project src/EquipmentBorrowing.Desktop
```

On a brand-new database EF Core may print a red "Failed executing DbCommand ... __EFMigrationsHistory" message first. This is the normal check for the history table before it exists; the migration then applies and ends with `Done.`

### 5. Initial data

On startup `DatabaseSeeder` inserts **3 students and 4 equipment items only when the database is empty**. It never overwrites or duplicates data in a database that already has rows. To reseed a disposable database, truncate the tables (`TRUNCATE "Borrowings","Students","Equipment" RESTART IDENTITY CASCADE;`) and restart the app.

### 6. Run and test

```powershell
dotnet build
dotnet test
dotnet run --project src/EquipmentBorrowing.Desktop
```

Screens: Borrow Equipment · Active Borrowings · Borrowing Records · Histories · Students · Manage Equipment.

**Safe failure demonstration (disposable database only).** The test seam `IFaultInjector` throws after the first borrowing of a multi-item checkout has been written, before commit:

```powershell
$env:EQUIPMENT_BORROWING_FAULT_POINT = "checkout-after-first-item"
dotnet run --project src/EquipmentBorrowing.Desktop
```

Remove it afterwards: `Remove-Item Env:EQUIPMENT_BORROWING_FAULT_POINT`.

### 7. Database design

| Table | Key points |
|---|---|
| `Students` | `Id` PK (identity); `StudentNumber` unique, case-insensitive (`citext`); required name; optional contact; `IsAllowedToBorrow` |
| `Equipment` | `Id` PK (identity); `Identifier` unique, case-insensitive (`citext`); required name; optional description; `IsAvailable` |
| `Borrowings` | `Id` PK; FK to `Students` and `Equipment`; `DateBorrowed`, `ExpectedReturnDate`, `ActualReturnDate` (`date`); `Status`; check constraints; **partial unique index** `UX_Borrowings_EquipmentId_Active` on `EquipmentId` where `Status = 'Active'` so an item can have only one active borrowing |

Dates are local calendar dates (`DateOnly` mapped to PostgreSQL `date`). The expected return date must be later than the checkout date. The limit is three active items per student.

### 8. Architecture decisions

```text
Avalonia View → ViewModel → Application Service → Repository abstraction → EF Core (Npgsql) → PostgreSQL
```

- **Layers:** Domain (entities), Application (services, interfaces, exceptions), Infrastructure (EF Core, repositories, migrations, seeder), Desktop (Views, ViewModels, composition root in `App.axaml.cs`). Views and ViewModels contain no SQL, no connection strings and no migration code.
- **DbContext lifetime:** the `DbContext` and repositories are **scoped**. A `DbContext` is not thread-safe and a long-lived UI object would keep stale tracked data. `IUseCaseExecutor` creates a new async DI scope for each UI operation, so each operation gets a fresh context. ViewModels are transient/singleton presentation objects that never hold a `DbContext`. The container is built with `ValidateScopes` and `ValidateOnBuild`.
- **Transaction boundary:** `IUnitOfWork.ExecuteInTransactionAsync` wraps revalidation and all writes of a use case. Current eligibility, active count, item availability and references are checked **inside** the transaction. UC-06 writes every borrowing and availability change or none.
- **Concurrency and integrity:** the database is the final authority. The partial unique index and unique indexes reject conflicting writes (SQLSTATE 23505), translated to `DuplicateValueException` and shown as a clear message. Updates are last-write-wins (no row version), documented as a known trade-off.
- **Errors:** known failures roll back and are reported without credentials (`PersistenceException`). If the connection is lost at commit, `CommitOutcomeUnknownException` tells staff the outcome is unknown, there is no automatic retry, and they must reconnect and refresh first (BR-18).
- **Responsiveness:** history and borrowing-list loading is asynchronous with a loading flag, separate empty/missing/error messages, and a request-id guard that discards stale responses (BR-19).
- **Search and sort (BR-17):** case-insensitive partial match on student name, student number and item name (`ILIKE` with escaped wildcards), status All/Active/Returned, sort by checkout or expected return date in either direction, borrowing `Id` ascending as the tie-breaker.
- **Dependency injection:** `Microsoft.Extensions.DependencyInjection` in `App.axaml.cs`; services scoped; ViewModels transient; `IFaultInjector` singleton.

### 9. Use-case coverage

Fourteen cases are implemented: UC-01 to UC-09 and UC-12 to UC-16. See the [suite](docs/Use-Case-Suite.md), [diagram](docs/Use-Case-Diagram.md) and [traceability matrix](docs/Traceability-Matrix.md). Deferred cases (UC-10, UC-11, UC-17 to UC-27) and future cases (UC-28 to UC-33) are out of scope.

### 10. Git history

Prior history from Laboratories 1 to 3 is preserved. Lab 4 work is committed in steps (PostgreSQL swap, schema upgrade, unit of work, management, multi-item checkout, histories and search, documentation). Show it with:

```powershell
git log --oneline
```

---

## Part II: Earlier documentation (Laboratories 1 to 3)

The sections below describe the earlier implementation stages. Lab 1 covers solution structure, dependency direction, use-case mapping and reflection. Lab 2 covers the Avalonia project, MVVM and borrow/return flows. Lab 3 records the SQLite transition. Use Part I for the Lab 4 PostgreSQL baseline and Lab 5 for current application setup.

### 1. Solution Structure

```text
EquipmentBorrowing/
│
├── EquipmentBorrowing.sln
│
├── src/
│   ├── EquipmentBorrowing.Domain/          Core business concepts and rules
│   ├── EquipmentBorrowing.Application/     Use cases / application services + repository interfaces
│   ├── EquipmentBorrowing.Infrastructure/  In-memory repository implementations
│   └── EquipmentBorrowing.ConsoleDemo/     Executable that wires everything together and demonstrates the flow
│
└── tests/
    └── EquipmentBorrowing.Tests/           Automated tests for BorrowEquipmentService
```

- **Domain** — `Student`, `Equipment`, `Borrowing`, `BorrowingStatus`. These
  classes know nothing about the application, storage, or UI. They only
  express the concepts and rules that belong to the problem itself (e.g. an
  Equipment can be marked borrowed/returned; a Student can be
  suspended/reinstated).

- **Application** — `BorrowEquipmentService` and the repository interfaces
  (`IStudentRepository`, `IEquipmentRepository`, `IBorrowingRepository`).
  This layer coordinates domain objects to carry out a use case, but never
  touches a database or a UI framework directly.

- **Infrastructure** — `InMemoryStudentRepository`,
  `InMemoryEquipmentRepository`, `InMemoryBorrowingRepository`. These are
  the current, temporary implementations of the Application layer's
  repository interfaces, using plain C# `List<T>` collections instead of a
  real database.

- **Tests** — xUnit tests covering the success case and each failure
  condition of `BorrowEquipmentService`.

---

### 2. Dependency Direction

```text
     ConsoleDemo (Executable / future Avalonia UI)
          │
          ▼
     Application
       │      ▲
       ▼      │
     Domain   │
              │
     Infrastructure
```

- `ConsoleDemo` depends on `Application`, `Domain`, and `Infrastructure`,
  because something has to construct the concrete repositories and hand them
  to the service. A future Avalonia UI project would take exactly this same
  role.
- `Application` depends on `Domain` (it coordinates domain objects) but
  **not** on `Infrastructure`. It only knows about repository *interfaces*.
- `Infrastructure` depends on `Application` (to implement its interfaces) and
  `Domain` (to store domain objects).
- `Domain` depends on nothing else in the solution — it is the innermost,
  most stable layer.

This means the arrow between Application and Infrastructure only exists
because Infrastructure implements Application's interfaces — Application
itself never references Infrastructure directly. This is what allows the
storage mechanism to be swapped later without changing Application code.

---

### 3. Use Case Mapping

```text
Actor: Student
Use Case: Borrow Equipment
Application Service: BorrowEquipmentService
Domain Objects Used: Student, Equipment, Borrowing, BorrowingStatus
Repository Interfaces Used: IStudentRepository, IEquipmentRepository, IBorrowingRepository
Infrastructure Implementations Used: InMemoryStudentRepository, InMemoryEquipmentRepository, InMemoryBorrowingRepository
```

---

### 4. Reflection

**1. Why should the application service depend on a repository interface
instead of directly depending on a database implementation?**

Because `BorrowEquipmentService` should only care about *what* data
operations it needs (get a student, get equipment, count active borrowings),
not *how* that data is stored. Depending on an interface means the service's
code never has to change if the storage technology changes — only a new
implementation of the interface has to be written and swapped in.

**2. Which parts of your current solution could remain unchanged if SQLite
were added later?**

The entire `Domain` project and the entire `Application` project (including
`BorrowEquipmentService` and all three repository interfaces) would remain
unchanged. Only `Infrastructure` would change — new classes like
`SqliteStudentRepository` would be added there, implementing the same
interfaces the in-memory classes implement today.

**3. Which project would eventually contain Avalonia Views?**

A new UI project (e.g. `EquipmentBorrowing.UI` or
`EquipmentBorrowing.Desktop`), sitting alongside `ConsoleDemo` at the same
level, depending on `Application` (and `Infrastructure`, to wire up
dependencies at startup) — the same relationship `ConsoleDemo` has now.

**4. Should an Avalonia button directly execute database queries? Why or why
not?**

No. A button's click handler should call an application service (like
`BorrowEquipmentService.ExecuteAsync`), the same way `ConsoleDemo` does. If
the UI executed SQL directly, the business rules (student allowed to borrow,
equipment availability, borrowing limits) would either be duplicated in the
UI layer or skipped entirely, and the rules would no longer be testable or
reusable outside that specific UI.

**5. What part of your implementation represents the actual business
operation requested by the actor?**

`BorrowEquipmentService.ExecuteAsync` — it is the single place where all six
borrowing rules are checked and where the actual decision to create (or
reject) a Borrowing record is made.

### Desktop Project

`EquipmentBorrowing.Desktop` is responsible for displaying information and
collecting input. It references Application, Infrastructure, and Domain, but
those three projects reference nothing back — they remain unaware Avalonia
exists.

### Updated Architecture

Avalonia View
    |  Binding / Command
    v
ViewModel
    |  Application Operation
    v
Application Service
    |
    +--> Domain
    |
    v
Repository Interface
    ^
    |
Infrastructure Implementation

### Borrow Equipment Flow

The user selects a student and equipment in EquipmentView, then clicks
"Borrow Equipment". This triggers EquipmentViewModel's BorrowCommand, which
performs presentation validation (is a student/equipment actually selected?)
before calling BorrowEquipmentService.ExecuteAsync. The service checks all
business rules and returns a result, which the ViewModel turns into a status
message. The equipment list is then reloaded so the UI reflects the new
availability state.

### Return Equipment Flow

The user selects an active borrowing in BorrowingsView and clicks "Return
Equipment". BorrowingsViewModel's ReturnCommand calls
ReturnEquipmentService.ExecuteAsync, which locates the borrowing, checks it
hasn't already been returned, updates its status, and marks the equipment
available again. The active borrowings list is reloaded afterward.

### Architectural Reflection

1. Why should the View not call a repository directly? Because the View
   would then need to know about storage details and would have no single
   place enforcing borrowing rules — logic would end up duplicated or
   skipped entirely.
2. Why should business rules not be implemented in the ViewModel? Because
   the ViewModel exists to manage presentation state, not to decide whether
   a borrowing is valid — that decision needs Student, Equipment, and other
   Borrowing records together, which is exactly what the Application service
   already does.
3. What is the responsibility of the ViewModel? To hold presentation state,
   expose commands the View can bind to, perform basic input validation, and
   delegate the actual operation to an application service.
4. Why can the existing Application layer work without knowing Avalonia is
   being used? Because it only depends on repository interfaces and plain
   C# types, none of which reference any UI framework.
5. What advantage comes from registering dependencies in one composition
   point? Changing an implementation (e.g. swapping in-memory repositories
   for SQLite ones later) only requires editing App.axaml.cs — no ViewModel
   or Service code changes.
6. If the in-memory repository were replaced by SQLite later, which parts
   should remain unchanged? Domain, Application (including both services
   and all three interfaces), and every View and ViewModel — only the
   Infrastructure implementations and the composition root registrations
   would change.

   
### Relational Database Design (Lab 3 version, extended in Lab 4)

See the [Lab 3 relational diagram](docs/Database-diagram.png). The diagram shows the original SQLite schema. Lab 4 adds `StudentNumber`, `Identifier`, `Contact`, `Description`, `ActualReturnDate`, the unique indexes and the partial unique index described in Part I, section 7.

Students(Id PK, Name, IsAllowedToBorrow)
Equipment(Id PK, Name, IsAvailable)
Borrowings(Id PK, StudentId FK -> Students.Id, EquipmentId FK -> Equipment.Id,
           DateBorrowed, ExpectedReturnDate, Status)

A Student has many Borrowings. A piece of Equipment has many Borrowings over
time. Each Borrowing references exactly one Student and one Equipment record
instead of repeating their details, avoiding duplicate data.

### SQLite and EF Core (Lab 3, superseded by PostgreSQL in Lab 4)

Microsoft.EntityFrameworkCore.Sqlite and Microsoft.EntityFrameworkCore.Design
were added to the Infrastructure and Desktop projects. The connection string
and DbContext registration live in the Desktop project's composition root
(App.axaml.cs) — the only place in the solution aware that SQLite is the
storage mechanism in use.

### DbContext

EquipmentBorrowingDbContext exposes the three DbSets (Students, Equipment,
Borrowings) and applies the entity configurations found in
Persistence/Configurations. It is only ever constructed and used inside
Infrastructure repository classes — never from a View or ViewModel.

### Repository Transition

IStudentRepository, IEquipmentRepository, and IBorrowingRepository are
unchanged from Lab 1. InMemoryStudentRepository, InMemoryEquipmentRepository,
and InMemoryBorrowingRepository still exist and are still used by
ConsoleDemo and Tests. The Desktop application's composition root now
registers EfStudentRepository, EfEquipmentRepository, and
EfBorrowingRepository instead, each backed by EquipmentBorrowingDbContext
and SQLite.

### Migration Process (Lab 3, superseded: see the PostgreSQL migration steps above)

At the Lab 3 stage, the migration commands were run from Package Manager Console with Default project set to
EquipmentBorrowing.Infrastructure and Startup project set to
EquipmentBorrowing.Desktop:

Add-Migration InitialCreate
Update-Database

### Generated SQL (Lab 3 SQLite)

The SQLite provider generated the output below using `ToQueryString()` with the historical model from `effcb1c` and EF Core SQLite 8.0.11. The archived project omits the provider reference, so it was supplied in a temporary copy for this inspection.

`db.Equipment.AsNoTracking()` reads the catalog without tracking the returned entities.

```sql
SELECT "e"."Id", "e"."IsAvailable", "e"."Name"
FROM "Equipment" AS "e"
```

`db.Borrowings.AsNoTracking().Where(b => b.Status == BorrowingStatus.Active)` returns only active borrowings. EF Core maps the status enum to the stored string value.

```sql
SELECT "b"."Id", "b"."DateBorrowed", "b"."EquipmentId", "b"."ExpectedReturnDate", "b"."Status", "b"."StudentId"
FROM "Borrowings" AS "b"
WHERE "b"."Status" = 'Active'
```

See [Lab 3 SQL exercises](docs/database-queries.sql.txt) for the separate handwritten SQL. The Lab 4 history query in `EfBorrowingQueryRepository` uses PostgreSQL joins, `ILIKE` filters, and an ID tie-breaker.

### Persistence Demonstration

A borrowing was created, the application was fully closed, and on relaunch
the Active Borrowings list still showed the same record, confirming data
survives beyond the application's runtime. The same was verified after a
return operation.

### Architectural Reflection

1. Why did the application not need to be completely rewritten when SQLite
   was introduced? Because Domain and Application only ever depended on
   repository interfaces, not on how data was stored.
2. Why should the ViewModel not use DbContext directly? It would bypass the
   Application layer's business rules and tie presentation code to a
   specific storage technology.
3. What responsibility does the repository implementation now perform? It
   translates interface calls into EF Core queries and commands against
   SQLite.
4. What is the purpose of an EF Core migration? It generates and applies the
   database schema from the C# entity configuration, keeping the schema
   reproducible and version controlled.
5. Why are foreign keys important in the borrowing database? They guarantee
   a Borrowing can never reference a Student or Equipment record that
   doesn't exist.
6. Why can a read-only query benefit from AsNoTracking()? EF Core skips
   change-tracking overhead for data that will only be displayed, not saved.
7. What would happen to the rest of the application if the SQLite
   implementation were replaced later by another database provider? Only
   the Infrastructure implementations and the composition root registration
   would change; Domain, Application, Views, and ViewModels would remain the
   same.
