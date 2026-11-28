using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using EquipmentBorrowing.Contracts;
using EquipmentBorrowing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace EquipmentBorrowing.Tests;

internal sealed class Lab6Host : IAsyncDisposable
{
    internal static readonly DateOnly D = new(2026, 11, 28);
    internal static readonly DateOnly Due = D.AddDays(2);
    private readonly string admin;
    private readonly string database = $"lab6_{Guid.NewGuid():N}";
    private Process? process;
    internal HttpClient Http { get; private set; } = null!;
    internal StudentDto[] Students { get; private set; } = [];
    internal EquipmentDto[] Items { get; private set; } = [];
    internal int S(int n) => Students[n - 1].Id;
    internal int E(int n) => Items[n - 1].Id;
    internal BorrowingDto[] Loans { get; private set; } = [];
    internal int B(int item) => Loans.Single(b => b.EquipmentId == E(item)).Id;
    internal int ProcessId => process!.Id;

    private Lab6Host(string admin) => this.admin = admin;

    internal static async Task<Lab6Host> StartAsync(bool fault = false)
    {
        var value = Environment.GetEnvironmentVariable("LAB6_POSTGRES")
            ?? throw new InvalidOperationException("Set LAB6_POSTGRES to a disposable PostgreSQL server with CREATEDB.");
        var admin = new NpgsqlConnectionStringBuilder(value);
        if (admin.Database != "postgres")
            throw new InvalidOperationException("LAB6_POSTGRES must connect to the postgres maintenance database.");
        var lab = new Lab6Host(admin.ConnectionString);
        await using (var connection = new NpgsqlConnection(lab.admin))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE {lab.database}", connection);
            await command.ExecuteNonQueryAsync();
        }

        try
        {
            await using (var db = lab.Fresh())
                await db.Database.MigrateAsync();
            var fixture = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "lab6-fixture.sql"));
            await lab.Sql(fixture);
            await lab.RunApi(fault);
            lab.Students = (await lab.Get<StudentDto[]>("students")).OrderBy(s => s.StudentNumber).ToArray();
            lab.Items = (await lab.Get<EquipmentDto[]>("equipment")).OrderBy(e => e.EquipmentCode).ToArray();
            lab.Loans = await lab.Get<BorrowingDto[]>("borrowings");
            return lab;
        }
        catch
        {
            await lab.DisposeAsync();
            throw;
        }
    }

    internal string ConnectionString => new NpgsqlConnectionStringBuilder(admin)
    {
        Database = database,
        Pooling = false
    }.ConnectionString;

    internal EquipmentBorrowingDbContext Fresh() => new(
        new DbContextOptionsBuilder<EquipmentBorrowingDbContext>().UseNpgsql(ConnectionString).Options);

    internal async Task<object?> Sql(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }

    internal async Task<string> Snapshot() => (string)(await Sql("""
        SELECT json_build_array(
          (SELECT json_agg(s ORDER BY "Id") FROM "Students" s),
          (SELECT json_agg(e ORDER BY "Id") FROM "Equipment" e),
          (SELECT json_agg(b ORDER BY "Id") FROM "Borrowings" b)
        )::text
        """))!;

    internal async Task RunApi(bool fault = false)
    {
        if (process is not null)
        {
            Http?.Dispose();
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            process.Dispose();
        }

        var info = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = AppContext.BaseDirectory
        };
        info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "EquipmentBorrowing.Api.dll"));
        info.Environment["ASPNETCORE_ENVIRONMENT"] = "Lab6";
        info.Environment["DOTNET_ENVIRONMENT"] = "Lab6";
        info.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:0";
        info.Environment["ConnectionStrings__EquipmentBorrowing"] = ConnectionString;
        info.Environment["Lab6__Date"] = D.ToString("yyyy-MM-dd");
        info.Environment["EQUIPMENT_BORROWING_FAULT_POINT"] = fault ? "checkout-after-first-item" : "";
        var listening = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var output = new System.Collections.Concurrent.ConcurrentQueue<string>();
        process = new Process { StartInfo = info, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            output.Enqueue(e.Data);
            var match = Regex.Match(e.Data, @"Now listening on: (http://127\.0\.0\.1:\d+)");
            if (match.Success) listening.TrySetResult(match.Groups[1].Value);
        };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) output.Enqueue(e.Data); };
        process.Exited += (_, _) => listening.TrySetException(new InvalidOperationException("API exited before listening."));
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            var url = await listening.Task.WaitAsync(TimeSpan.FromSeconds(25));
            Http = new HttpClient { BaseAddress = new Uri(url + "/api/v1/"), Timeout = TimeSpan.FromSeconds(15) };
        }
        catch (Exception error)
        {
            throw new InvalidOperationException("The API test process failed to start. " + string.Join("\n", output), error);
        }
    }

    internal async Task<T> Get<T>(string uri)
    {
        using var response = await Http.GetAsync(uri);
        return await Read<T>(response, 200);
    }

    internal static async Task<T> Read<T>(HttpResponseMessage response, int status)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True((int)response.StatusCode == status,
            $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri}: expected {status}, got {(int)response.StatusCode}. {body}");
        return Assert.IsType<T>(await response.Content.ReadFromJsonAsync<T>());
    }

    public async ValueTask DisposeAsync()
    {
        Http?.Dispose();
        if (process is not null)
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            process.Dispose();
        }
        await using var connection = new NpgsqlConnection(admin);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE {database} WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }
}
