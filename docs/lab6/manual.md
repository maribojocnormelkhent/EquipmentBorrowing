# Manual acceptance

Executed on 2026-11-28 in the actual Avalonia desktop window, with the Lab 6 API and a separately seeded PostgreSQL 18 database. D was fixed to 2026-11-28. The database held the fictitious S1–S4/E1–E7 records. The checks used interactive UI observation and a separate PowerShell HTTP client.

## MA6-01 Desktop responsiveness, outage and recovery

**Expected** — A delayed read displays loading feedback while the window remains interactive. Stopping the API produces an understandable connection error. Restoring it allows a refresh without unintended writes.

**Observed** — A 12-second delay on the Borrowing Records GET displayed “Loading…”. Clicking Students while that GET was pending changed screens immediately and loaded the four fixture students. After the API was stopped, reopening Borrowing Records displayed “Could not reach the API. Check that it is running and refresh.” The window remained usable. After the API was restored with the delay removed, Search displayed “4 record(s) found.” The PostgreSQL snapshot digest was identical before stop and after recovery.

**Result** — Passed. See [HTTP and PostgreSQL evidence](manual-http.txt). The incorrect pre-fix message is documented in [defect D6-04](defects.md).

## MA6-02 Independent API and cross-client synchronization

**Expected** — The API can run with its desktop closed. Its OpenAPI specification matches the routes and schemas. An independent HTTP update persists in PostgreSQL and appears after a desktop refresh.

**Observed** — Before launching the Lab 6 desktop, an independent catalog GET returned HTTP 200 and seven rows. OpenAPI returned 11 route paths carrying the 16 operations. The OpenAPI regression check covers method, route, operation ID, status, request/response and component schema consistency against the submitted Lab 5 snapshot. Manage Equipment initially showed the camera's original description. A separate HTTP client resolved the camera ID from the catalog and sent one PUT. That PUT and the subsequent GET each returned 200 with the new description and unavailable status. Fresh psql showed the matching ID and values, with seven equipment and four borrowing records. Clicking Search in Manage Equipment displayed the same new description and retained `Available: False`.

Source inspection confirmed that desktop project references are Application, Domain and Contracts. `App.axaml.cs` registers an `EquipmentApiClient` built with `HttpClient`; the ViewModels use this client for requests. PostgreSQL and EF registration live in the API composition root. See [HTTP and PostgreSQL evidence](manual-http.txt), [desktop capture](evidence/ma6-02-refresh.jpg), [desktop project](../../src/EquipmentBorrowing.Desktop/EquipmentBorrowing.Desktop.csproj), and [composition root](../../src/EquipmentBorrowing.Desktop/App.axaml.cs).

**Result** — Passed.
