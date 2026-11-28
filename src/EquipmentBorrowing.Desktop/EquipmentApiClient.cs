using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using EquipmentBorrowing.Application.Services;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Domain;

namespace EquipmentBorrowing.Desktop;

public sealed class EquipmentApiClient(HttpClient http)
{
    public async Task<IReadOnlyList<Student>> StudentsAsync(string? search = null) =>
        (await SendAsync<StudentDto[]>(HttpMethod.Get, $"students?search={Escape(search)}")).Select(ToStudent).ToArray();

    public async Task<IReadOnlyList<Equipment>> EquipmentAsync(string? search = null, bool availableOnly = false)
    {
        var items = await SendAsync<EquipmentDto[]>(HttpMethod.Get, $"equipment?available={availableOnly}");
        var term = search?.Trim() ?? "";
        return items.Where(item => item.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                                   item.EquipmentCode.Contains(term, StringComparison.OrdinalIgnoreCase))
            .Select(ToEquipment).ToArray();
    }

    public async Task<OperationResult<Student>> RegisterAsync(RegisterStudentRequest request) =>
        OperationResult<Student>.Ok(ToStudent(await SendAsync<StudentDto>(HttpMethod.Post, "students",
            new StudentInput(request.StudentNumber!, request.Name!, request.Contact))), "Student registered.");
    public async Task<OperationResult<Student>> UpdateAsync(UpdateStudentRequest request) =>
        OperationResult<Student>.Ok(ToStudent(await SendAsync<StudentDto>(HttpMethod.Put, $"students/{request.StudentId}",
            new StudentInput(request.StudentNumber!, request.Name!, request.Contact))), "Student updated.");
    public async Task<OperationResult<Student>> SetEligibilityAsync(int id, bool allowed) =>
        OperationResult<Student>.Ok(ToStudent(await SendAsync<StudentDto>(HttpMethod.Patch, $"students/{id}/eligibility",
            new EligibilityInput(allowed))), "Eligibility saved.");
    public async Task<OperationResult<Equipment>> RegisterAsync(RegisterEquipmentRequest request) =>
        OperationResult<Equipment>.Ok(ToEquipment(await SendAsync<EquipmentDto>(HttpMethod.Post, "equipment",
            new EquipmentInput(request.Identifier!, request.Name!, request.Description))), "Equipment registered.");
    public async Task<OperationResult<Equipment>> UpdateAsync(UpdateEquipmentRequest request) =>
        OperationResult<Equipment>.Ok(ToEquipment(await SendAsync<EquipmentDto>(HttpMethod.Put, $"equipment/{request.EquipmentId}",
            new EquipmentInput(request.Identifier!, request.Name!, request.Description))), "Equipment updated.");

    public async Task<BorrowEquipmentResult> BorrowAsync(BorrowEquipmentRequest request) =>
        BorrowEquipmentResult.Ok(ToBorrowing(await SendAsync<BorrowingDto>(HttpMethod.Post, "borrowings",
            new CheckoutInput(request.StudentId, request.EquipmentId, DateOnly.FromDateTime(request.ExpectedReturnDate)))));
    public async Task<ReturnEquipmentResult> ReturnAsync(ReturnEquipmentRequest request) =>
        ReturnEquipmentResult.Ok(ToBorrowing(await SendAsync<BorrowingDto>(HttpMethod.Post,
            $"borrowings/{request.BorrowingId}/return", new ReturnInput())));
    public async Task<OperationResult<IReadOnlyList<Borrowing>>> CheckoutAsync(CheckOutMultipleRequest request)
    {
        var result = await SendAsync<BatchDto>(HttpMethod.Post, "checkout-requests",
            new BatchInput(request.StudentId, request.EquipmentIds.ToArray(), DateOnly.FromDateTime(request.ExpectedReturnDate)));
        return OperationResult<IReadOnlyList<Borrowing>>.Ok(result.Borrowings.Select(ToBorrowing).ToArray(),
            $"Checked out {result.Borrowings.Length} items.");
    }

    public Task<IReadOnlyList<BorrowingDetail>> GetActiveAsync() =>
        SearchAsync(new BorrowingSearchCriteria(Status: BorrowingStatusFilter.Active));
    public Task<IReadOnlyList<BorrowingDetail>> SearchAsync(BorrowingSearchCriteria criteria)
    {
        var sort = criteria.SortBy == BorrowingSortField.ExpectedReturnDate ? "expectedReturnDate" : "borrowedDate";
        var direction = criteria.Direction == SortDirection.Descending ? "desc" : "asc";
        return ReadBorrowingsAsync($"borrowings?search={Escape(criteria.SearchText)}&status={criteria.Status}&sort={sort}&direction={direction}");
    }

    public Task<OperationResult<IReadOnlyList<BorrowingDetail>>> GetStudentHistoryAsync(int id) =>
        HistoryAsync($"students/{id}/borrowings");
    public Task<OperationResult<IReadOnlyList<BorrowingDetail>>> GetEquipmentHistoryAsync(int id) =>
        HistoryAsync($"equipment/{id}/borrowings");

    private async Task<OperationResult<IReadOnlyList<BorrowingDetail>>> HistoryAsync(string path) =>
        OperationResult<IReadOnlyList<BorrowingDetail>>.Ok(await ReadBorrowingsAsync(path), "History loaded.");

    private async Task<IReadOnlyList<BorrowingDetail>> ReadBorrowingsAsync(string path) =>
        (await SendAsync<BorrowingDto[]>(HttpMethod.Get, path)).Select(item =>
            new BorrowingDetail(item.Id, item.StudentId, item.StudentNumber!, item.StudentName!,
                item.EquipmentId, item.EquipmentCode!, item.EquipmentName!, item.BorrowedDate,
                item.ExpectedReturnDate, item.ReturnedDate, Enum.Parse<BorrowingStatus>(item.Status))).ToArray();

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType());

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            var message = method == HttpMethod.Get
                ? "Could not reach the API. Check that it is running and refresh."
                : "No HTTP response from the API. The save outcome is unknown. Refresh and verify before retrying.";
            throw new ApiClientException(message);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                ApiError? error = null;
                try { error = await response.Content.ReadFromJsonAsync<ApiError>(); }
                catch (Exception ex) when (ex is JsonException or System.IO.IOException or HttpRequestException) { }

                var status = (int)response.StatusCode;
                var message = error?.Message ?? "The API could not complete the request.";
                throw new ApiClientException($"HTTP {status}: {message}");
            }

            try
            {
                return await response.Content.ReadFromJsonAsync<T>() ?? throw new JsonException();
            }
            catch (Exception error) when (error is JsonException or System.IO.IOException or HttpRequestException)
            {
                throw new ApiClientException(method == HttpMethod.Get
                    ? "The API response could not be read. Refresh and try again."
                    : "The save response could not be read. Refresh and verify before retrying.");
            }
        }
    }

    private static string Escape(string? value) => Uri.EscapeDataString(value ?? "");
    private static Student ToStudent(StudentDto dto) =>
        new(dto.Id, dto.FullName, dto.StudentNumber, dto.IsEligible, dto.Contact);
    private static Equipment ToEquipment(EquipmentDto dto) =>
        new(dto.Id, dto.Name, dto.EquipmentCode, dto.IsAvailable, dto.Description);
    private static Borrowing ToBorrowing(BorrowingDto dto)
    {
        var borrowing = new Borrowing(dto.Id, dto.StudentId, dto.EquipmentId, dto.BorrowedDate, dto.ExpectedReturnDate);
        if (dto.ReturnedDate is { } date)
            borrowing.MarkReturned(date);
        return borrowing;
    }
}

internal sealed class ApiClientException(string message) : Exception(message);
