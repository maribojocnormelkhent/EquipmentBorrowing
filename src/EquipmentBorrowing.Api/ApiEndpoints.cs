using EquipmentBorrowing.Application.Interfaces;
using EquipmentBorrowing.Application.Services;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Domain;

internal static class ApiEndpoints
{
    public static void Map(RouteGroupBuilder api)
    {
        api.MapGet("/equipment", async Task<IResult> (string? available, IEquipmentRepository repository, CancellationToken ct) =>
        {
            if (available is not null && !bool.TryParse(available, out _)) return Invalid("available must be true or false.");
            return Results.Ok((await repository.SearchAsync(null, available is not null && bool.Parse(available), ct)).Select(ToDto).ToArray());
        })
        .WithName("API-01")
        .Produces<EquipmentDto[]>(200)
        .Produces<ApiError>(400)
        .Produces<ApiError>(500);

        api.MapGet("/students", async Task<IResult> (string? search, StudentManagementService service, CancellationToken ct) =>
        {
            return Results.Ok((await service.SearchAsync(search, ct)).Select(ToDto).ToArray());
        })
        .WithName("API-02")
        .Produces<StudentDto[]>(200)
        .Produces<ApiError>(400)
        .Produces<ApiError>(500);

        api.MapGet("/students/{id}", async Task<IResult> (string id, IStudentRepository repository, CancellationToken ct) =>
        {
            return int.TryParse(id, out var key) && await repository.GetByIdAsync(key, ct) is { } student ? Results.Ok(ToDto(student)) : Missing();
        })
        .WithName("API-03")
        .Produces<StudentDto>(200)
        .Produces<ApiError>(404)
        .Produces<ApiError>(500);

        api.MapPost("/students", async Task<IResult> (StudentInput input, StudentManagementService service, CancellationToken ct) =>
        {
            var result = await service.RegisterAsync(new(input.StudentNumber, input.FullName, input.Contact), ct);
            return result.Success ? Results.Created($"/api/v1/students/{result.Value!.Id}", ToDto(result.Value)) : Failure(result.Message);
        })
        .WithName("API-04")
        .Produces<StudentDto>(201)
        .Produces<ApiError>(400)
        .Produces<ApiError>(409)
        .Produces<ApiError>(500);

        api.MapPut("/students/{id}", async Task<IResult> (string id, StudentInput input, StudentManagementService service, CancellationToken ct) =>
        {
            if (!int.TryParse(id, out var key)) return Missing();
            var result = await service.UpdateAsync(new(key, input.StudentNumber, input.FullName, input.Contact), ct);
            return result.Success ? Results.Ok(ToDto(result.Value!)) : Failure(result.Message);
        })
        .WithName("API-05")
        .Produces<StudentDto>(200)
        .Produces<ApiError>(400)
        .Produces<ApiError>(404)
        .Produces<ApiError>(409)
        .Produces<ApiError>(500);

        api.MapPatch("/students/{id}/eligibility", async Task<IResult> (string id, EligibilityInput input, StudentManagementService service, CancellationToken ct) =>
        {
            if (!int.TryParse(id, out var key)) return Missing();
            var result = await service.SetEligibilityAsync(key, input.IsEligible, ct);
            return result.Success ? Results.Ok(ToDto(result.Value!)) : Failure(result.Message);
        })
        .WithName("API-06")
        .Produces<StudentDto>(200)
        .Produces<ApiError>(400)
        .Produces<ApiError>(404)
        .Produces<ApiError>(500);

        api.MapGet("/equipment/{id}", async Task<IResult> (string id, IEquipmentRepository repository, CancellationToken ct) =>
        {
            return int.TryParse(id, out var key) && await repository.GetByIdAsync(key, ct) is { } item ? Results.Ok(ToDto(item)) : Missing();
        })
        .WithName("API-07")
        .Produces<EquipmentDto>(200)
        .Produces<ApiError>(404)
        .Produces<ApiError>(500);

        api.MapPost("/equipment", async Task<IResult> (EquipmentInput input, EquipmentManagementService service, CancellationToken ct) =>
        {
            var result = await service.RegisterAsync(new(input.EquipmentCode, input.Name, input.Description), ct);
            return result.Success ? Results.Created($"/api/v1/equipment/{result.Value!.Id}", ToDto(result.Value)) : Failure(result.Message);
        })
        .WithName("API-08")
        .Produces<EquipmentDto>(201)
        .Produces<ApiError>(400)
        .Produces<ApiError>(409)
        .Produces<ApiError>(500);

        api.MapPut("/equipment/{id}", async Task<IResult> (string id, EquipmentInput input, EquipmentManagementService service, CancellationToken ct) =>
        {
            if (!int.TryParse(id, out var key)) return Missing();
            var result = await service.UpdateAsync(new(key, input.EquipmentCode, input.Name, input.Description), ct);
            return result.Success ? Results.Ok(ToDto(result.Value!)) : Failure(result.Message);
        })
        .WithName("API-09")
        .Produces<EquipmentDto>(200)
        .Produces<ApiError>(400)
        .Produces<ApiError>(404)
        .Produces<ApiError>(409)
        .Produces<ApiError>(500);

        api.MapPost("/borrowings", async Task<IResult> (CheckoutInput input, BorrowEquipmentService service, TimeProvider clock, CancellationToken ct) =>
        {
            if (input.StudentId <= 0 || input.EquipmentId <= 0 || input.ExpectedReturnDate <= DateOnly.FromDateTime(clock.GetLocalNow().DateTime))
                return Invalid("Provide student and equipment IDs and a return date after today.");
            var result = await service.ExecuteAsync(new(input.StudentId, input.EquipmentId, input.ExpectedReturnDate.ToDateTime(TimeOnly.MinValue)), ct);
            return result.Success ? Results.Created($"/api/v1/borrowings/{result.Borrowing!.Id}", ToDto(result.Borrowing)) : Failure(result.ErrorMessage!);
        })
        .WithName("API-10")
        .Produces<BorrowingDto>(201)
        .Produces<ApiError>(400)
        .Produces<ApiError>(404)
        .Produces<ApiError>(409)
        .Produces<ApiError>(500);

        api.MapPost("/checkout-requests", async Task<IResult> (BatchInput input, CheckOutMultipleService service, TimeProvider clock, CancellationToken ct) =>
        {
            if (input.StudentId <= 0 || input.EquipmentIds is null || input.EquipmentIds.Length < 2 ||
                input.EquipmentIds.Any(id => id <= 0) || input.EquipmentIds.Distinct().Count() != input.EquipmentIds.Length ||
                input.ExpectedReturnDate <= DateOnly.FromDateTime(clock.GetLocalNow().DateTime))
                return Invalid("Provide a student ID, at least two distinct equipment IDs and a return date after today.");
            var result = await service.ExecuteAsync(new(input.StudentId, input.EquipmentIds, input.ExpectedReturnDate.ToDateTime(TimeOnly.MinValue)), ct);
            return result.Success ? Results.Json(new BatchDto(result.Value!.Select(ToDto).ToArray()), statusCode: 201) : Failure(result.Message);
        })
        .WithName("API-11")
        .Produces<BatchDto>(201)
        .Produces<ApiError>(400)
        .Produces<ApiError>(404)
        .Produces<ApiError>(409)
        .Produces<ApiError>(500);

        api.MapPost("/borrowings/{id}/return", async Task<IResult> (string id, ReturnInput input, ReturnEquipmentService service, CancellationToken ct) =>
        {
            if (!int.TryParse(id, out var key)) return Missing();
            var result = await service.ExecuteAsync(new(key), ct);
            return result.Success ? Results.Ok(ToDto(result.Borrowing!)) : Failure(result.ErrorMessage!);
        })
        .WithName("API-12")
        .Produces<BorrowingDto>(200)
        .Produces<ApiError>(400)
        .Produces<ApiError>(404)
        .Produces<ApiError>(409)
        .Produces<ApiError>(500);

        api.MapGet("/borrowings/{id}", async Task<IResult> (string id, IBorrowingRepository repository, CancellationToken ct) =>
        {
            return int.TryParse(id, out var key) && await repository.GetByIdAsync(key, ct) is { } borrowing ? Results.Ok(ToDto(borrowing)) : Missing();
        })
        .WithName("API-13")
        .Produces<BorrowingDto>(200)
        .Produces<ApiError>(404)
        .Produces<ApiError>(500);

        api.MapGet("/borrowings", async Task<IResult> (string? search, string? status, string? sort, string? direction, BorrowingQueryService service, CancellationToken ct) =>
        {
            if (status is not (null or "All" or "Active" or "Returned") ||
                sort is not (null or "borrowedDate" or "expectedReturnDate") ||
                direction is not (null or "asc" or "desc"))
                return Invalid("Unsupported status, sort, or direction.");
            var criteria = new BorrowingSearchCriteria(search, Enum.Parse<BorrowingStatusFilter>(status ?? "All"),
                sort == "expectedReturnDate" ? BorrowingSortField.ExpectedReturnDate : BorrowingSortField.CheckoutDate,
                direction == "desc" ? SortDirection.Descending : SortDirection.Ascending);
            return Results.Ok((await service.SearchAsync(criteria, ct)).Select(ToDto).ToArray());
        })
        .WithName("API-14")
        .Produces<BorrowingDto[]>(200)
        .Produces<ApiError>(400)
        .Produces<ApiError>(500);

        api.MapGet("/students/{id}/borrowings", async Task<IResult> (string id, BorrowingQueryService service, CancellationToken ct) =>
        {
            if (!int.TryParse(id, out var key)) return Missing();
            var result = await service.GetStudentHistoryAsync(key, ct);
            return result.Success ? Results.Ok(result.Value!.Select(ToDto).ToArray()) : Failure(result.Message);
        })
        .WithName("API-15")
        .Produces<BorrowingDto[]>(200)
        .Produces<ApiError>(404)
        .Produces<ApiError>(500);

        api.MapGet("/equipment/{id}/borrowings", async Task<IResult> (string id, BorrowingQueryService service, CancellationToken ct) =>
        {
            if (!int.TryParse(id, out var key)) return Missing();
            var result = await service.GetEquipmentHistoryAsync(key, ct);
            return result.Success ? Results.Ok(result.Value!.Select(ToDto).ToArray()) : Failure(result.Message);
        })
        .WithName("API-16")
        .Produces<BorrowingDto[]>(200)
        .Produces<ApiError>(404)
        .Produces<ApiError>(500);
    }

    private static IResult Failure(string message)
    {
        if (message.Contains("does not exist", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("no longer exists", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("was not found", StringComparison.OrdinalIgnoreCase))
            return Missing();

        if (message.Contains("required", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("characters", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("later than", StringComparison.OrdinalIgnoreCase))
            return Invalid(message);

        return Results.Conflict(new ApiError("conflict", message));
    }

    private static IResult Missing() =>
        Results.NotFound(new ApiError("not_found", "The requested resource was not found. Refresh and select again."));
    private static IResult Invalid(string message) => Results.BadRequest(new ApiError("invalid_request", message));

    private static StudentDto ToDto(Student student) =>
        new(student.Id, student.StudentNumber, student.Name, student.Contact, student.IsAllowedToBorrow);
    private static EquipmentDto ToDto(Equipment item) =>
        new(item.Id, item.Identifier, item.Name, item.Description, item.IsAvailable);
    private static BorrowingDto ToDto(Borrowing borrowing) =>
        new(borrowing.Id, borrowing.StudentId, borrowing.EquipmentId, borrowing.DateBorrowed,
            borrowing.ExpectedReturnDate, borrowing.ActualReturnDate, borrowing.Status.ToString());
    private static BorrowingDto ToDto(BorrowingDetail borrowing) =>
        new(borrowing.Id, borrowing.StudentId, borrowing.EquipmentId, borrowing.DateBorrowed,
            borrowing.ExpectedReturnDate, borrowing.ActualReturnDate, borrowing.Status.ToString(),
            borrowing.StudentNumber, borrowing.StudentName, borrowing.EquipmentIdentifier, borrowing.EquipmentName);
}
