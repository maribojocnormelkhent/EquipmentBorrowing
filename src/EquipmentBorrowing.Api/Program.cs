using System.Text.Json.Serialization;
using EquipmentBorrowing.Application.Exceptions;
using EquipmentBorrowing.Application.Interfaces;
using EquipmentBorrowing.Application.Services;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Infrastructure;
using EquipmentBorrowing.Infrastructure.Persistence;
using EquipmentBorrowing.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
TimeProvider clock = TimeProvider.System;
if (builder.Environment.IsEnvironment("Lab6") && builder.Configuration["Lab6:Date"] is { } date)
    clock = new Lab6Clock(DateOnly.ParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
builder.Services.AddSingleton(clock);
var connection = builder.Configuration.GetConnectionString("EquipmentBorrowing");
builder.Services.AddDbContext<EquipmentBorrowingDbContext>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();
builder.Services.AddScoped<IStudentRepository, EfStudentRepository>();
builder.Services.AddScoped<IEquipmentRepository, EfEquipmentRepository>();
builder.Services.AddScoped<IBorrowingRepository, EfBorrowingRepository>();
builder.Services.AddScoped<IBorrowingQueryRepository, EfBorrowingQueryRepository>();
builder.Services.AddScoped<BorrowEquipmentService>();
builder.Services.AddScoped<ReturnEquipmentService>();
builder.Services.AddScoped<CheckOutMultipleService>();
builder.Services.AddScoped<StudentManagementService>();
builder.Services.AddScoped<EquipmentManagementService>();
builder.Services.AddScoped<BorrowingQueryService>();
builder.Services.AddSingleton<IFaultInjector, EnvironmentFaultInjector>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.AddOpenApi();

var app = builder.Build();
if (args.Contains("--migrate"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<EquipmentBorrowingDbContext>().Database.MigrateAsync();
    return;
}

app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception error) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
    {
        var badRequest = error as BadHttpRequestException;
        var status = badRequest?.StatusCode ?? 500;
        var response = error switch
        {
            BadHttpRequestException => new ApiError("invalid_request", "Send JSON with the fields and types described in OpenAPI."),
            CommitOutcomeUnknownException => new ApiError("outcome_unknown", "The save outcome is unknown. Refresh and verify the saved state before retrying."),
            _ => new ApiError("server_error", "The server could not complete the request. Refresh before retrying.")
        };
        if (status == 500)
            app.Logger.LogError("Request {Method} {Path} failed ({FailureType}). Trace {TraceId}",
                context.Request.Method, context.Request.Path, error.GetType().Name, context.TraceIdentifier);
        context.Response.Clear();
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(response);
    }
});

app.UseStatusCodePages(async status =>
{
    var response = status.HttpContext.Response;
    await response.WriteAsJsonAsync(response.StatusCode switch
    {
        404 => new ApiError("not_found", "The requested resource was not found."),
        405 => new ApiError("method_not_allowed", "This route does not support that HTTP method."),
        _ => new ApiError("request_failed", "The server could not process the request.")
    });
});
if (app.Environment.IsEnvironment("Lab6") &&
    app.Configuration.GetValue<int>("Lab6:BorrowingReadDelayMs") is > 0 and <= 12000)
{
    var delay = app.Configuration.GetValue<int>("Lab6:BorrowingReadDelayMs");
    app.Use(async (context, next) =>
    {
        if (HttpMethods.IsGet(context.Request.Method) && context.Request.Path == "/api/v1/borrowings")
            await Task.Delay(delay, context.RequestAborted);
        await next(context);
    });
}

app.MapOpenApi();
ApiEndpoints.Map(app.MapGroup("/api/v1"));
await app.RunAsync();
sealed class Lab6Clock(DateOnly date) : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public override DateTimeOffset GetUtcNow() => new(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
}
