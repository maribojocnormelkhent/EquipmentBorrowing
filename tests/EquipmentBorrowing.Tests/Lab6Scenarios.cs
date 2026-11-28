using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using EquipmentBorrowing.Application.Services;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Desktop;
using EquipmentBorrowing.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using Xunit.Abstractions;
using static EquipmentBorrowing.Tests.Lab6Host;

namespace EquipmentBorrowing.Tests;

public sealed partial class Lab6Scenarios(ITestOutputHelper evidence)
{
    private static async Task<T> Post<T>(Lab6Host lab, string path, object input, int status)
    {
        using var response = await lab.Http.PostAsJsonAsync(path, input);
        return await Read<T>(response, status);
    }

    private static async Task<T> Put<T>(Lab6Host lab, string path, object input, int status)
    {
        using var response = await lab.Http.PutAsJsonAsync(path, input);
        return await Read<T>(response, status);
    }

    private static async Task Error(HttpResponseMessage response, int status, string code)
    {
        using (response)
        {
            var error = await Read<ApiError>(response, status);
            Assert.Equal(code, error.Code);
            Assert.False(string.IsNullOrWhiteSpace(error.Message));
            Assert.DoesNotContain("Exception", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Password=", error.Message, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static CheckoutInput Issue(Lab6Host lab, int student, int item) => new(lab.S(student), lab.E(item), Due);
    private static BatchInput Batch(Lab6Host lab, int student) => new(lab.S(student), [lab.E(2), lab.E(6)], Due);
    private static Task<BorrowingDto> Return(Lab6Host lab, int id) =>
        Post<BorrowingDto>(lab, $"borrowings/{id}/return", new ReturnInput(), 200);

    private static void Active(BorrowingDto loan, int student, int item)
    {
        Assert.True(loan.Id > 0);
        Assert.Equal((student, item, D, Due, (DateOnly?)null, "Active"),
            (loan.StudentId, loan.EquipmentId, loan.BorrowedDate, loan.ExpectedReturnDate, loan.ReturnedDate, loan.Status));
    }

    private static async Task Persisted(Lab6Host lab, BorrowingDto loan)
    {
        await using var db = lab.Fresh();
        var row = await db.Borrowings.AsNoTracking().SingleAsync(x => x.Id == loan.Id);
        Assert.Equal((loan.StudentId, loan.EquipmentId, loan.BorrowedDate, loan.ExpectedReturnDate, loan.ReturnedDate, loan.Status),
            (row.StudentId, row.EquipmentId, row.DateBorrowed, row.ExpectedReturnDate, row.ActualReturnDate, row.Status.ToString()));
        Assert.Equal(loan.Status == "Returned", (await db.Equipment.SingleAsync(x => x.Id == loan.EquipmentId)).IsAvailable);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TC6_U01_Catalog(bool empty)
    {
        await using var lab = await StartAsync();
        if (empty) await lab.Sql("""TRUNCATE "Borrowings", "Equipment" """);
        var before = await lab.Snapshot();
        var items = (await lab.Get<EquipmentDto[]>("equipment")).OrderBy(x => x.EquipmentCode).ToArray();
        if (empty) Assert.Empty(items);
        else
        {
            Assert.Equal(new[] { "Camera", "Laptop", "Projector", "Tablet", "Microphone", "Tripod", "Speaker" }, items.Select(x => x.Name));
            Assert.Equal(Enumerable.Range(1, 7).Select(n => $"EQ-{n:000}"), items.Select(x => x.EquipmentCode));
            Assert.Equal(new[] { false, true, true, false, false, true, true }, items.Select(x => x.IsAvailable));
            Assert.Equal(7, items.Select(x => x.Id).Where(id => id > 0).Distinct().Count());
        }
        Assert.Equal(before, await lab.Snapshot());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TC6_U02_Available(bool none)
    {
        await using var lab = await StartAsync();
        if (none) await lab.Sql("""UPDATE "Equipment" SET "IsAvailable" = false""");
        var before = await lab.Snapshot();
        var items = await lab.Get<EquipmentDto[]>("equipment?available=true");
        Assert.Equal(none ? Enumerable.Empty<int>() : new[] { lab.E(2), lab.E(3), lab.E(6), lab.E(7) }.Order(), items.Select(x => x.Id).Order());
        Assert.All(items, item => Assert.True(item.IsAvailable));
        Assert.Equal(before, await lab.Snapshot());
    }

    [Fact]
    public async Task TC6_U03_Single()
    {
        await using var lab = await StartAsync();
        using var response = await lab.Http.PostAsJsonAsync("borrowings", Issue(lab, 4, 2));
        var loan = await Read<BorrowingDto>(response, 201);
        Active(loan, lab.S(4), lab.E(2));
        Assert.Equal($"/api/v1/borrowings/{loan.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(loan, await lab.Get<BorrowingDto>(response.Headers.Location!.OriginalString));
        await Persisted(lab, loan);
        Assert.Equal(1L, await lab.Sql($"""SELECT count(*) FROM "Borrowings" WHERE "StudentId"={lab.S(4)}"""));
    }

    [Fact]
    public async Task TC6_U04_Active()
    {
        await using var lab = await StartAsync();
        var before = await lab.Snapshot();
        var loans = await lab.Get<BorrowingDto[]>("borrowings?status=Active");
        Assert.Equal(new[] { lab.B(1), lab.B(4), lab.B(5) }.Order(), loans.Select(x => x.Id).Order());
        Assert.All(loans, x =>
        {
            var item = lab.Items.Single(i => i.Id == x.EquipmentId);
            Assert.Equal((item.EquipmentCode, item.Name, "Active"), (x.EquipmentCode, x.EquipmentName, x.Status));
            var student = lab.Students[x.EquipmentId == lab.E(1) ? 0 : 2];
            Assert.Equal((student.Id, student.StudentNumber, student.FullName), (x.StudentId, x.StudentNumber, x.StudentName));
        });
        Assert.Equal(before, await lab.Snapshot());
    }

    [Fact]
    public async Task TC6_U05_Return()
    {
        await using var lab = await StartAsync();
        var original = await lab.Get<BorrowingDto>($"borrowings/{lab.B(1)}");
        var returned = await Return(lab, original.Id);
        Assert.Equal(original with { ReturnedDate = D, Status = "Returned" }, returned);
        Assert.Equal(returned, await lab.Get<BorrowingDto>($"borrowings/{original.Id}"));
        await Persisted(lab, returned);
        var before = await lab.Snapshot();
        await Error(await lab.Http.PostAsJsonAsync($"borrowings/{original.Id}/return", new ReturnInput()), 409, "conflict");
        Assert.Equal(before, await lab.Snapshot());
    }

    [Fact]
    public async Task TC6_U06_Multi()
    {
        await using var lab = await StartAsync();
        var loans = (await Post<BatchDto>(lab, "checkout-requests", Batch(lab, 4), 201)).Borrowings;
        Assert.Equal(new[] { lab.E(2), lab.E(6) }.Order(), loans.Select(x => x.EquipmentId).Order());
        Assert.Equal(2, loans.Select(x => x.Id).Distinct().Count());
        foreach (var loan in loans)
        {
            Active(loan, lab.S(4), loan.EquipmentId);
            await Persisted(lab, loan);
        }
        Assert.Equal(2L, await lab.Sql($"""SELECT count(*) FROM "Borrowings" WHERE "StudentId"={lab.S(4)}"""));
        evidence.WriteLine($"HTTP 201; fresh PostgreSQL confirmed active IDs {loans[0].Id}, {loans[1].Id} and both items unavailable.");
    }

    [Fact]
    public async Task TC6_U07_StudentHistory()
    {
        await using var lab = await StartAsync();
        var before = await lab.Snapshot();
        Assert.Equal(lab.Students[0], await lab.Get<StudentDto>($"students/{lab.S(1)}"));
        var loans = await lab.Get<BorrowingDto[]>($"students/{lab.S(1)}/borrowings");
        Assert.Equal(2, loans.Length);
        AssertHistory(lab, loans.Single(x => x.Id == lab.B(1)), 1, false);
        AssertHistory(lab, loans.Single(x => x.Id == lab.B(3)), 3, true);
        Assert.Empty(await lab.Get<BorrowingDto[]>($"students/{lab.S(4)}/borrowings"));
        await Error(await lab.Http.GetAsync("students/999999/borrowings"), 404, "not_found");
        Assert.Equal(before, await lab.Snapshot());
    }

    [Fact]
    public async Task TC6_U08_ItemHistory()
    {
        await using var lab = await StartAsync();
        var before = await lab.Snapshot();
        Assert.Equal(lab.Items[0], await lab.Get<EquipmentDto>($"equipment/{lab.E(1)}"));
        foreach (var n in new[] { 1, 3 })
            AssertHistory(lab, Assert.Single(await lab.Get<BorrowingDto[]>($"equipment/{lab.E(n)}/borrowings")), n, n == 3);
        Assert.Empty(await lab.Get<BorrowingDto[]>($"equipment/{lab.E(2)}/borrowings"));
        await Error(await lab.Http.GetAsync("equipment/999999/borrowings"), 404, "not_found");
        Assert.Equal(before, await lab.Snapshot());
    }

    private static void AssertHistory(Lab6Host lab, BorrowingDto row, int item, bool returned)
    {
        Assert.Equal((lab.B(item), lab.S(1), lab.E(item), lab.Students[0].FullName, lab.Items[item - 1].Name),
            (row.Id, row.StudentId, row.EquipmentId, row.StudentName, row.EquipmentName));
        Assert.Equal((D.AddDays(returned ? -8 : -9), D.AddDays(returned ? 2 : -1), returned ? D.AddDays(-2) : (DateOnly?)null,
            returned ? "Returned" : "Active"), (row.BorrowedDate, row.ExpectedReturnDate, row.ReturnedDate, row.Status));
    }

    [Theory]
    [InlineData("search=cRu", 1, 3)]
    [InlineData("search=t-30", 4, 5)]
    [InlineData("search=OjEc", 3)]
    [InlineData("status=All", 1, 3, 4, 5)]
    [InlineData("status=Active", 1, 4, 5)]
    [InlineData("status=Returned", 3)]
    [InlineData("sort=borrowedDate&direction=asc", 1, 3, 4, 5)]
    [InlineData("sort=borrowedDate&direction=desc", 4, 5, 3, 1)]
    [InlineData("sort=expectedReturnDate&direction=asc", 1, 3, 4, 5)]
    [InlineData("sort=expectedReturnDate&direction=desc", 3, 4, 5, 1)]
    [InlineData("search=aDa&status=Active&sort=expectedReturnDate&direction=desc", 1)]
    [InlineData("search=nomatch")]
    [InlineData("")]
    public async Task TC6_U09_Search(string query, params int[] expected)
    {
        await using var lab = await StartAsync();
        var before = await lab.Snapshot();
        var loans = await lab.Get<BorrowingDto[]>($"borrowings?{query}");
        Assert.Equal((query.Length == 0 ? new[] { 1, 3, 4, 5 } : expected).Select(lab.B), loans.Select(x => x.Id));
        Assert.Equal(before, await lab.Snapshot());
    }

    private static async Task<StudentDto> RegisterStudent(Lab6Host lab)
    {
        using var response = await lab.Http.PostAsJsonAsync("students", new StudentInput(" ST-500 ", "Eli Santos", "eli@example.test"));
        var student = await Read<StudentDto>(response, 201);
        Assert.True(student.Id > 0);
        Assert.Equal(new StudentDto(student.Id, "ST-500", "Eli Santos", "eli@example.test", true), student);
        Assert.Equal($"/api/v1/students/{student.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(student, await lab.Get<StudentDto>(response.Headers.Location!.OriginalString));
        await using var db = lab.Fresh();
        var stored = await db.Students.AsNoTracking().SingleAsync(x => x.Id == student.Id);
        Assert.Equal(student, new StudentDto(stored.Id, stored.StudentNumber, stored.Name, stored.Contact, stored.IsAllowedToBorrow));
        Assert.Equal(5, await db.Students.CountAsync());
        return student;
    }

    [Fact]
    public async Task TC6_U12_RegisterStudent()
    {
        await using var lab = await StartAsync();
        await RegisterStudent(lab);
    }

    [Fact]
    public async Task TC6_U13_UpdateStudent()
    {
        await using var lab = await StartAsync();
        var original = lab.Students[0];
        Assert.Equal(original, Assert.Single(await lab.Get<StudentDto[]>("students?search=ST-100")));
        Assert.Empty(await lab.Get<StudentDto[]>("students?search=no-match"));
        Assert.Equal(original, await lab.Get<StudentDto>($"students/{original.Id}"));
        var updated = await Put<StudentDto>(lab, $"students/{original.Id}", new StudentInput("ST-100", "Ada Reyes", "ada@example.test"), 200);
        Assert.Equal(original with { FullName = "Ada Reyes", Contact = "ada@example.test" }, updated);
        var history = await lab.Get<BorrowingDto[]>($"students/{original.Id}/borrowings");
        var expected = lab.Loans.Where(x => x.StudentId == original.Id).OrderBy(x => x.Id).ToArray();
        Assert.Equal(expected.Select(x => x with { StudentName = updated.FullName }), history.OrderBy(x => x.Id));
        await using var db = lab.Fresh();
        var row = await db.Students.SingleAsync(x => x.Id == original.Id);
        Assert.Equal((updated.FullName, updated.Contact), (row.Name, row.Contact));
        Assert.Equal(expected.Select(x => (x.Id, x.StudentId, x.EquipmentId)),
            (await db.Borrowings.Where(x => x.StudentId == original.Id).OrderBy(x => x.Id).ToListAsync()).Select(x => (x.Id, x.StudentId, x.EquipmentId)));
    }

    [Fact]
    public async Task TC6_U14_Eligibility()
    {
        await using var lab = await StartAsync();
        var uri = $"students/{lab.S(1)}/eligibility";
        using var denied = await lab.Http.PatchAsJsonAsync(uri, new EligibilityInput(false));
        Assert.Equal(lab.Students[0] with { IsEligible = false }, await Read<StudentDto>(denied, 200));
        var before = await lab.Snapshot();
        await Error(await lab.Http.PostAsJsonAsync("borrowings", Issue(lab, 1, 2)), 409, "conflict");
        Assert.Equal(before, await lab.Snapshot());
        Assert.Equal("Active", (await lab.Get<BorrowingDto>($"borrowings/{lab.B(1)}")).Status);
        var returned = await Return(lab, lab.B(1));
        Assert.Equal(("Returned", (DateOnly?)D), (returned.Status, returned.ReturnedDate));
        using var allowed = await lab.Http.PatchAsJsonAsync(uri, new EligibilityInput(true));
        Assert.Equal(lab.Students[0], await Read<StudentDto>(allowed, 200));
        var loan = await Post<BorrowingDto>(lab, "borrowings", Issue(lab, 1, 2), 201);
        Active(loan, lab.S(1), lab.E(2));
        await Persisted(lab, returned);
        await Persisted(lab, loan);
    }

    private static async Task<EquipmentDto> RegisterItem(Lab6Host lab)
    {
        using var response = await lab.Http.PostAsJsonAsync("equipment", new EquipmentInput("EQ-008", "Monitor", "HDMI"));
        var item = await Read<EquipmentDto>(response, 201);
        Assert.True(item.Id > 0);
        Assert.Equal(new EquipmentDto(item.Id, "EQ-008", "Monitor", "HDMI", true), item);
        Assert.Equal($"/api/v1/equipment/{item.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(item, await lab.Get<EquipmentDto>(response.Headers.Location!.OriginalString));
        await using var db = lab.Fresh();
        var row = await db.Equipment.SingleAsync(x => x.Id == item.Id);
        Assert.Equal(item, new EquipmentDto(row.Id, row.Identifier, row.Name, row.Description, row.IsAvailable));
        Assert.Equal(8, await db.Equipment.CountAsync());
        return item;
    }

    [Fact]
    public async Task TC6_U15_RegisterEquipment()
    {
        await using var lab = await StartAsync();
        await RegisterItem(lab);
        var before = await lab.Snapshot();
        await Error(await lab.Http.PostAsJsonAsync("equipment", new EquipmentInput("EQ-001", "Duplicate", null)), 409, "conflict");
        Assert.Equal(before, await lab.Snapshot());
    }

    [Fact]
    public async Task TC6_U16_UpdateEquipment()
    {
        await using var lab = await StartAsync();
        var original = lab.Items[0];
        var path = $"equipment/{original.Id}";
        Assert.Equal(original, await lab.Get<EquipmentDto>(path));
        var updated = await Put<EquipmentDto>(lab, path, new EquipmentInput("EQ-001", "Camera", "Spare lens"), 200);
        Assert.Equal(original with { Description = "Spare lens" }, updated);
        var history = Assert.Single(await lab.Get<BorrowingDto[]>($"{path}/borrowings"));
        AssertHistory(lab, history, 1, false);
        await Persisted(lab, history);
        await using var db = lab.Fresh();
        Assert.Equal("Spare lens", (await db.Equipment.SingleAsync(x => x.Id == original.Id)).Description);
    }
}
