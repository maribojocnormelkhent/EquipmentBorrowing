# Execution record

The Release run on 2026-11-28 used the .NET 10 SDK, real Kestrel processes and PostgreSQL 18. All tests had their assertions enabled. D = 2026-11-28. See the [Release TRX](evidence/lab6-final.trx) for individual theory rows, runtimes and their actual results.

| Run | Passed | Total | Evidence |
| --- | ---: | ---: | --- |
| Full regression | 80 | 80 | [Release TRX](evidence/lab6-final.trx) |
| Lab 6 automated objectives and OpenAPI | 64 | 64 | [Release TRX](evidence/lab6-final.trx) |
| Prior unit suite | 16 | 16 | [Release TRX](evidence/lab6-final.trx) |
| Manual acceptance | 2 | 2 | [Manual evidence](manual.md) |

### OpenAPI consistency

Implementation [Lab6_OpenApi_MatchesHttpContract](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs). Expected 16 operations with the specified paths, methods, operation IDs, JSON response statuses and schemas. The checked-in Lab 5 OpenAPI document provides the baseline for request definitions, parameter details and component schemas. Result **Passed**. For the initial failure and correction see [D6-03](defects.md).

### TC6-U01

**Catalog** · [TC6_U01_Catalog](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 200 seven named items with unique IDs and exact availability, or empty list | Exact seeded and empty results; snapshot unchanged. | Passed (2/2) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U02

**Available filtering** · [TC6_U02_Available](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 200 only E2/E3/E6/E7, or [] if none available | Exact available IDs and empty branch; snapshot unchanged. | Passed (2/2) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U03

**Single borrowing** · [TC6_U03_Single](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 201 with Location; GET 200; one active row due D+2 | Matching response/Location and fresh row; E2 unavailable. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U04

**Active borrowings** · [TC6_U04_Active](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 200 E1/E4/E5 with linked student and item details | Exact three active IDs and relationships; returned record excluded. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U05

**Return and history** · [TC6_U05_Return](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 200 Returned on D; repeat 409 | Original row and dates retained, E1 available and repeat unchanged. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U06

**Atomic multi-item success** · [TC6_U06_Multi](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 201 two distinct active S4 records for E2/E6 | Both IDs persisted with correct relationships and unavailable items. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U07

**Student history** · [TC6_U07_StudentHistory](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 200 active E1 and returned E3; [] for S4; missing 404 | Exact S1 history with dates, status and relationships; empty and missing distinct. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U08

**Equipment history** · [TC6_U08_ItemHistory](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 200 correct histories, [] for E2; missing 404 | Exact item/student relationships and statuses; empty and missing distinct. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U09

**Search and ordering** · [TC6_U09_Search](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| Case-insensitive match across three fields; all filters and sorts; ID tie-break; combination, no match and reset | Exact result IDs in all search/filter/sort combinations; unchanged snapshot. | Passed (13/13) | [D6-01](defects.md), retest passed | [Release TRX](evidence/lab6-final.trx) |

### TC6-U12

**Register student** · [TC6_U12_RegisterStudent](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 201 ST-500 with Location and eligible default; GET 200 | Exact DTO and durable row with generated identity and fields. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U13

**Update student** · [TC6_U13_UpdateStudent](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 200 matching and no-match search; 200 update/history with retained identity | Name/contact updated and active/returned foreign keys retained. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U14

**Eligibility transitions** · [TC6_U14_Eligibility](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| Restrict 200; issue 409; return/permit 200; issue 201 | Rejected write unchanged; original return and later successful loan persisted. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U15

**Register equipment** · [TC6_U15_RegisterEquipment](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 201 with Location and available default; duplicate 409 | New row persisted once; duplicate left snapshot unchanged. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-U16

**Update equipment** · [TC6_U16_UpdateEquipment](../../tests/EquipmentBorrowing.Tests/Lab6Scenarios.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 200 description edit preserving availability and history | Correct DTO, history and fresh database row. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-E01

**Normalized uniqueness and database constraints** · [TC6_E01_Constraints](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| Variant duplicate requests return 409; direct PostgreSQL bypass rejects duplicate, invalid FK and invalid date | Matched expected HTTP and SQLSTATE codes; snapshots unchanged. | Passed (8/8) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-E02

**Limit boundaries** · [TC6_E02_Limits](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 201 at exactly three active for single and batch; 409 over limit | Active counts and item states matched all three independent subcases. | Passed (3/3) | [D6-02](defects.md), retest passed | [Release TRX](evidence/lab6-final.trx) |

### TC6-E03

**Protocol errors** · [TC6_E03_Protocol](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| Safe 400/404/405/409 with rejected writes unchanged | Validated safe structured bodies and fresh snapshots for every request. | Passed (10/10) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-E04

**PostgreSQL rollback** · [TC6_E04_Rollback](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 500 after real write; fresh state equals before | AFTER INSERT probe advanced once; before and after row snapshots equal. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-E05

**Stale and conflicting state** · [TC6_E05_StaleAndActiveIndex](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| First issue 201; stale single/batch 409; direct active duplicate rejected | PostgreSQL active index rejected duplicate; one active E2 loan and E6 unchanged. | Passed (2/2) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-E06

**Optional/protected fields** · [TC6_E06_ProtectedFields](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| 200 clears optional values; blanks/protected yield 400 and duplicates 409 | Nulls persisted; all rejected edits left rows unchanged and all history retained. | Passed (7/7) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-E07

**Transport and uncertain outcome** · [TC6_E07a_Unreachable](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs), [TC6_E07b_Reachable500](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs), [TC6_E07c_LostAcknowledgement](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| Unreachable GET has no status; reached server returns safe 500; lost acknowledgement is unknown until independently checked | One attempt for simulated refusal and acknowledgement loss; reached 500 left snapshot unchanged; suppressed 201 independently verified both writes. | Passed (3/3) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### TC6-E08

**Fresh connections and restart** · [TC6_E08_PersistenceAcrossActualRestart](../../tests/EquipmentBorrowing.Tests/Lab6Edges.cs)

| Expected | Observed | Status | Defect and retest | Evidence |
| --- | --- | --- | --- | --- |
| Creates and issue 201; return/retrieval 200; same state after process restart | Fresh contexts confirmed active and returned states; different API PID and matching post-restart snapshots. | Passed (1/1) | None observed in this scenario | [Release TRX](evidence/lab6-final.trx) |

### MA6-01

Expected a responsive window during delay, meaningful unreachable feedback and recovery after restart. Observed loading and navigation while the GET was pending, the connection error, four records after refresh, and identical database digests. **Passed** after [D6-04](defects.md). See the [manual observations](manual.md#ma6-01-desktop-responsiveness-outage-and-recovery) and [HTTP/SQL evidence](manual-http.txt).

### MA6-02

Expected API independence, OpenAPI consistency and cross-client synchronization. Observed HTTP 200 with the desktop closed, matching OpenAPI paths and schemas, HTTP 200 for an external PUT and GET, an identical fresh PostgreSQL row and the updated desktop display. **Passed**. See the [manual observations](manual.md#ma6-02-independent-api-and-cross-client-synchronization) and [desktop evidence](evidence/ma6-02-refresh.jpg).
