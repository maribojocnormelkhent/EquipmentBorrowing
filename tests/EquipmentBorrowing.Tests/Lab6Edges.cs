using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EquipmentBorrowing.Application.Services;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Desktop;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static EquipmentBorrowing.Tests.Lab6Host;

namespace EquipmentBorrowing.Tests;

public sealed partial class Lab6Scenarios
{
    [Theory]
    [InlineData("student-create")]
    [InlineData("student-update")]
    [InlineData("equipment-create")]
    [InlineData("equipment-update")]
    [InlineData("student-db")]
    [InlineData("equipment-db")]
    [InlineData("foreign-key")]
    [InlineData("due-date")]
    public async Task TC6_E01_Constraints(string scenario)
    {
        await using var lab = await StartAsync();
        var before = await lab.Snapshot();
        switch (scenario)
        {
            case "student-create":
                await Error(await lab.Http.PostAsJsonAsync("students", new StudentInput(" st-100 ", "Duplicate", null)), 409, "conflict");
                break;
            case "student-update":
                await Error(await lab.Http.PutAsJsonAsync($"students/{lab.S(4)}", new StudentInput(" st-100 ", "Duplicate", null)), 409, "conflict");
                break;
            case "equipment-create":
                await Error(await lab.Http.PostAsJsonAsync("equipment", new EquipmentInput(" eq-001 ", "Duplicate", null)), 409, "conflict");
                break;
            case "equipment-update":
                await Error(await lab.Http.PutAsJsonAsync($"equipment/{lab.E(2)}", new EquipmentInput(" eq-001 ", "Duplicate", null)), 409, "conflict");
                break;
            default:
                var (sql, state) = scenario switch
                {
                    "student-db" => ("""INSERT INTO "Students" ("StudentNumber","Name","IsAllowedToBorrow") VALUES ('st-100','Duplicate',true)""", "23505"),
                    "equipment-db" => ("""INSERT INTO "Equipment" ("Identifier","Name","IsAvailable") VALUES ('eq-001','Duplicate',true)""", "23505"),
                    "foreign-key" => (BorrowingInsert(999999, lab.E(2)), "23503"),
                    _ => (BorrowingInsert(lab.S(4), lab.E(2), "2026-11-28"), "23514")
                };
                var error = await Assert.ThrowsAsync<PostgresException>(() => lab.Sql(sql));
                Assert.Equal(state, error.SqlState);
                evidence.WriteLine($"PostgreSQL independently rejected {scenario}: SQLSTATE {error.SqlState}, {error.ConstraintName}.");
                break;
        }
        Assert.Equal(before, await lab.Snapshot());
    }

    private static string BorrowingInsert(int student, int item, string due = "2026-11-30") => $"""
        INSERT INTO "Borrowings" ("StudentId","EquipmentId","DateBorrowed","ExpectedReturnDate","Status")
        VALUES ({student},{item},'2026-11-28','{due}','Active')
        """;

    [Theory]
    [InlineData(3, false, 201, 3)]
    [InlineData(1, true, 201, 3)]
    [InlineData(3, true, 409, 2)]
    public async Task TC6_E02_Limits(int student, bool batch, int status, int total)
    {
        await using var lab = await StartAsync();
        var before = await lab.Snapshot();
        if (!batch)
            Active(await Post<BorrowingDto>(lab, "borrowings", Issue(lab, student, 2), status), lab.S(student), lab.E(2));
        else if (status == 201)
        {
            var result = await Post<BatchDto>(lab, "checkout-requests", Batch(lab, student), status);
            Assert.Equal(new[] { lab.E(2), lab.E(6) }.Order(), result.Borrowings.Select(x => x.EquipmentId).Order());
        }
        else
        {
            await Error(await lab.Http.PostAsJsonAsync("checkout-requests", Batch(lab, student)), status, "conflict");
            Assert.Equal(before, await lab.Snapshot());
        }
        await using var db = lab.Fresh();
        Assert.Equal(total, await db.Borrowings.CountAsync(x => x.StudentId == lab.S(student) && x.Status == Domain.BorrowingStatus.Active));
        Assert.Equal(status != 201, (await db.Equipment.SingleAsync(x => x.Id == lab.E(2))).IsAvailable);
        Assert.Equal(!batch || status != 201, (await db.Equipment.SingleAsync(x => x.Id == lab.E(6))).IsAvailable);
    }

    [Theory]
    [InlineData("malformed", 400, "invalid_request")]
    [InlineData("student-field", 400, "invalid_request")]
    [InlineData("equipment-field", 400, "invalid_request")]
    [InlineData("date", 400, "invalid_request")]
    [InlineData("duplicate-items", 400, "invalid_request")]
    [InlineData("filter", 400, "invalid_request")]
    [InlineData("missing", 404, "not_found")]
    [InlineData("route", 404, "not_found")]
    [InlineData("verb", 405, "method_not_allowed")]
    [InlineData("conflict", 409, "conflict")]
    public async Task TC6_E03_Protocol(string scenario, int status, string code)
    {
        await using var lab = await StartAsync();
        var before = await lab.Snapshot();
        var response = scenario switch
        {
            "malformed" => await lab.Http.PostAsync("borrowings", new StringContent("{broken", Encoding.UTF8, "application/json")),
            "student-field" => await lab.Http.PostAsJsonAsync("students", new StudentInput(" ", "Name", null)),
            "equipment-field" => await lab.Http.PostAsJsonAsync("equipment", new EquipmentInput("EQ-008", "", null)),
            "date" => await lab.Http.PostAsJsonAsync("borrowings", Issue(lab, 4, 2) with { ExpectedReturnDate = D }),
            "duplicate-items" => await lab.Http.PostAsJsonAsync("checkout-requests", new BatchInput(lab.S(4), [lab.E(2), lab.E(2)], Due)),
            "filter" => await lab.Http.GetAsync("borrowings?status=unknown"),
            "missing" => await lab.Http.PostAsJsonAsync("borrowings", Issue(lab, 4, 2) with { EquipmentId = 999999 }),
            "route" => await lab.Http.GetAsync("unknown-route"),
            "verb" => await lab.Http.DeleteAsync("borrowings"),
            _ => await lab.Http.PostAsJsonAsync("borrowings", Issue(lab, 2, 2))
        };
        await Error(response, status, code);
        Assert.Equal(before, await lab.Snapshot());
    }

    private const string WriteProbe = """
        CREATE SEQUENCE lab6_write_probe;
        CREATE FUNCTION lab6_probe() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
          PERFORM nextval('lab6_write_probe');
          RETURN NEW;
        END $$;
        CREATE TRIGGER lab6_borrowing_insert AFTER INSERT ON "Borrowings"
          FOR EACH ROW EXECUTE FUNCTION lab6_probe();
        """;

    [Fact]
    public async Task TC6_E04_Rollback()
    {
        await using var lab = await StartAsync(fault: true);
        await lab.Sql(WriteProbe);
        var before = await lab.Snapshot();
        Assert.Equal(false, await lab.Sql("SELECT is_called FROM lab6_write_probe"));
        await Error(await lab.Http.PostAsJsonAsync("checkout-requests", Batch(lab, 4)), 500, "server_error");
        Assert.Equal(true, await lab.Sql("SELECT is_called FROM lab6_write_probe"));
        Assert.Equal(1L, await lab.Sql("SELECT last_value FROM lab6_write_probe"));
        Assert.Equal(before, await lab.Snapshot());
        evidence.WriteLine("HTTP 500 server_error; AFTER INSERT probe advanced once; independent fresh snapshots were identical.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TC6_E05_StaleAndActiveIndex(bool batch)
    {
        await using var lab = await StartAsync();
        Assert.Contains(await lab.Get<EquipmentDto[]>("equipment?available=true"), x => x.Id == lab.E(2));
        var first = await Post<BorrowingDto>(lab, "borrowings", Issue(lab, 4, 2), 201);
        Active(first, lab.S(4), lab.E(2));
        var before = await lab.Snapshot();
        await Error(batch
            ? await lab.Http.PostAsJsonAsync("checkout-requests", Batch(lab, 1))
            : await lab.Http.PostAsJsonAsync("borrowings", Issue(lab, 1, 2)), 409, "conflict");
        var rejected = await Assert.ThrowsAsync<PostgresException>(() => lab.Sql(BorrowingInsert(lab.S(1), lab.E(2))));
        Assert.Equal(("23505", "UX_Borrowings_EquipmentId_Active"), (rejected.SqlState, rejected.ConstraintName));
        Assert.Equal(1L, await lab.Sql($"""SELECT count(*) FROM "Borrowings" WHERE "EquipmentId"={lab.E(2)} AND "Status"='Active'"""));
        Assert.Equal(true, await lab.Sql($"""SELECT "IsAvailable" FROM "Equipment" WHERE "Id"={lab.E(6)}"""));
        Assert.Equal(before, await lab.Snapshot());
        evidence.WriteLine($"HTTP 201 then 409; fresh active count 1; SQLSTATE {rejected.SqlState} indexed conflict; E6 available.");
    }

    [Theory]
    [InlineData("student-clear", 200)]
    [InlineData("equipment-clear", 200)]
    [InlineData("student-blank", 400)]
    [InlineData("equipment-blank", 400)]
    [InlineData("student-duplicate", 409)]
    [InlineData("equipment-duplicate", 409)]
    [InlineData("equipment-protected", 400)]
    public async Task TC6_E06_ProtectedFields(string scenario, int status)
    {
        await using var lab = await StartAsync();
        var before = await lab.Snapshot();
        if (scenario == "student-clear")
        {
            var s = lab.Students[0];
            Assert.NotNull(s.Contact);
            Assert.Equal(s with { Contact = null }, await Put<StudentDto>(lab, $"students/{s.Id}", new StudentInput(s.StudentNumber, s.FullName, null), 200));
            await using var db = lab.Fresh();
            Assert.Null((await db.Students.SingleAsync(x => x.Id == s.Id)).Contact);
        }
        else if (scenario == "equipment-clear")
        {
            var e = lab.Items[0];
            Assert.NotNull(e.Description);
            Assert.Equal(e with { Description = null }, await Put<EquipmentDto>(lab, $"equipment/{e.Id}", new EquipmentInput(e.EquipmentCode, e.Name, null), 200));
            await using var db = lab.Fresh();
            Assert.Null((await db.Equipment.SingleAsync(x => x.Id == e.Id)).Description);
        }
        else
        {
            var response = scenario switch
            {
                "student-blank" => await lab.Http.PutAsJsonAsync($"students/{lab.S(1)}", new StudentInput("ST-100", " ", null)),
                "equipment-blank" => await lab.Http.PutAsJsonAsync($"equipment/{lab.E(1)}", new EquipmentInput("EQ-001", " ", null)),
                "student-duplicate" => await lab.Http.PutAsJsonAsync($"students/{lab.S(1)}", new StudentInput("ST-200", "Ada Cruz", null)),
                "equipment-duplicate" => await lab.Http.PutAsJsonAsync($"equipment/{lab.E(1)}", new EquipmentInput("EQ-002", "Camera", null)),
                _ => await lab.Http.PutAsJsonAsync($"equipment/{lab.E(1)}", new { equipmentCode = "EQ-001", name = "Camera", isAvailable = true })
            };
            await Error(response, status, status == 400 ? "invalid_request" : "conflict");
            Assert.Equal(before, await lab.Snapshot());
        }
        foreach (var loan in lab.Loans)
        {
            var history = await lab.Get<BorrowingDto[]>($"equipment/{loan.EquipmentId}/borrowings");
            Assert.Equal(loan, Assert.Single(history));
            await Persisted(lab, loan);
        }
    }

    private sealed class Transport(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        internal int Attempts { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Attempts++;
            return send(request, token);
        }
    }

    [Fact]
    public async Task TC6_E07a_Unreachable()
    {
        using var transport = new Transport((_, _) => throw new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused"));
        using var http = new HttpClient(transport) { BaseAddress = new Uri("http://localhost/api/v1/") };
        var api = new EquipmentApiClient(http);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => api.EquipmentAsync());
        Assert.Contains("Could not reach the API", error.Message);
        Assert.DoesNotContain("HTTP ", error.Message);
        Assert.Equal(1, transport.Attempts);
        evidence.WriteLine("Controlled connection refusal; no response or HTTP status; one send attempt.");
    }

    [Fact]
    public async Task TC6_E07b_Reachable500()
    {
        await using var lab = await StartAsync(fault: true);
        var before = await lab.Snapshot();
        var api = new EquipmentApiClient(lab.Http);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => api.CheckoutAsync(new(lab.S(4), [lab.E(2), lab.E(6)], Due.ToDateTime(TimeOnly.MinValue))));
        Assert.Equal("HTTP 500: The server could not complete the request. Refresh before retrying.", error.Message);
        Assert.Equal(before, await lab.Snapshot());
        evidence.WriteLine(error.Message + " Fresh PostgreSQL snapshot unchanged.");
    }

    [Fact]
    public async Task TC6_E07c_LostAcknowledgement()
    {
        await using var lab = await StartAsync();
        using var transport = new Transport(async (request, cancellationToken) =>
        {
            using var forwarded = new HttpRequestMessage(request.Method, request.RequestUri) { Content = request.Content };
            using var response = await lab.Http.SendAsync(forwarded, cancellationToken);
            await Read<BatchDto>(response, 201);
            throw new HttpRequestException(HttpRequestError.ResponseEnded, "Write acknowledgement lost");
        });
        using var http = new HttpClient(transport) { BaseAddress = lab.Http.BaseAddress };
        var api = new EquipmentApiClient(http);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => api.CheckoutAsync(new(lab.S(4), [lab.E(2), lab.E(6)], Due.ToDateTime(TimeOnly.MinValue))));
        Assert.Contains("save outcome is unknown", error.Message);
        Assert.Contains("verify before retrying", error.Message);
        Assert.Equal(1, transport.Attempts);
        await using var db = lab.Fresh();
        var ids = await db.Borrowings.Where(x => x.StudentId == lab.S(4) && x.Status == Domain.BorrowingStatus.Active)
            .Select(x => x.EquipmentId).ToArrayAsync();
        Assert.Equal(new[] { lab.E(2), lab.E(6) }.Order(), ids.Order());
        Assert.Equal(2, await db.Equipment.CountAsync(x => ids.Contains(x.Id) && !x.IsAvailable));
        evidence.WriteLine("Real HTTP 201 suppressed by transport double; client reported unknown outcome after one send; independent PostgreSQL confirmed both records and states.");
    }

    [Fact]
    public async Task TC6_E08_PersistenceAcrossActualRestart()
    {
        await using var lab = await StartAsync();
        var student = await RegisterStudent(lab);
        var item = await RegisterItem(lab);
        var loan = await Post<BorrowingDto>(lab, "borrowings", new CheckoutInput(student.Id, item.Id, Due), 201);
        Active(loan, student.Id, item.Id);
        await Persisted(lab, loan);
        var returned = await Return(lab, loan.Id);
        Assert.Equal(loan with { ReturnedDate = D, Status = "Returned" }, returned);
        await Persisted(lab, returned);
        var snapshot = await lab.Snapshot();
        var firstPid = lab.ProcessId;
        await lab.RunApi();
        Assert.NotEqual(firstPid, lab.ProcessId);
        Assert.Equal(student, await lab.Get<StudentDto>($"students/{student.Id}"));
        Assert.Equal(item, await lab.Get<EquipmentDto>($"equipment/{item.Id}"));
        Assert.Equal(returned, await lab.Get<BorrowingDto>($"borrowings/{loan.Id}"));
        await Persisted(lab, returned);
        Assert.Equal(snapshot, await lab.Snapshot());
        evidence.WriteLine($"Stopped API PID {firstPid}, started PID {lab.ProcessId}; all three GETs returned 200; fresh PostgreSQL matched returned loan {loan.Id} and original snapshot.");
    }

    [Fact]
    public async Task Lab6_OpenApi_MatchesHttpContract()
    {
        await using var lab = await StartAsync();
        var document = await lab.Get<JsonElement>("/openapi/v1.json");
        var paths = document.GetProperty("paths");
        using var baseline = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "lab5-openapi.json")));
        Assert.True(JsonElement.DeepEquals(baseline.RootElement.GetProperty("paths"), paths),
            "Live route definitions, parameters and request/response contracts differ from the submitted Lab 5 snapshot.");
        Assert.True(JsonElement.DeepEquals(baseline.RootElement.GetProperty("components"), document.GetProperty("components")),
            "Live component schemas differ from the submitted Lab 5 snapshot.");
        (string path, string method, int[] statuses)[] contracts =
        [
            ("equipment", "get", [200,400,500]), ("students", "get", [200,400,500]),
            ("students/{id}", "get", [200,404,500]), ("students", "post", [201,400,409,500]),
            ("students/{id}", "put", [200,400,404,409,500]), ("students/{id}/eligibility", "patch", [200,400,404,500]),
            ("equipment/{id}", "get", [200,404,500]), ("equipment", "post", [201,400,409,500]),
            ("equipment/{id}", "put", [200,400,404,409,500]), ("borrowings", "post", [201,400,404,409,500]),
            ("checkout-requests", "post", [201,400,404,409,500]), ("borrowings/{id}/return", "post", [200,400,404,409,500]),
            ("borrowings/{id}", "get", [200,404,500]), ("borrowings", "get", [200,400,500]),
            ("students/{id}/borrowings", "get", [200,404,500]), ("equipment/{id}/borrowings", "get", [200,404,500])
        ];
        Assert.Equal(contracts.Length, paths.EnumerateObject().Sum(x => x.Value.EnumerateObject().Count()));
        for (var i = 0; i < contracts.Length; i++)
        {
            var (path, method, statuses) = contracts[i];
            var operation = paths.GetProperty($"/api/v1/{path}").GetProperty(method);
            Assert.Equal($"API-{i + 1:00}", operation.GetProperty("operationId").GetString());
            var responses = operation.GetProperty("responses");
            Assert.Equal(statuses, responses.EnumerateObject().Select(x => int.Parse(x.Name)).Order());
            Assert.All(responses.EnumerateObject(), x =>
                Assert.True(x.Value.GetProperty("content").GetProperty("application/json").GetProperty("schema").EnumerateObject().Any()));
        }
    }
}
