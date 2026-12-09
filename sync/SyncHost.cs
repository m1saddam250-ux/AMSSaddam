using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using CreativeAccountant.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace CreativeAccountant.Sync;

public static class SyncHost
{
    public const int Port = 5088;
    public static string ApiKey { get; private set; } = "";
    public static string Addresses { get; private set; } = "";

    public static async Task StartAsync(AccountingStore store, AccountingLedgerStore ledgerStore)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CreativeAccountant");
        Directory.CreateDirectory(folder);
        var keyFile = Path.Combine(folder, "sync.key");
        if (!File.Exists(keyFile))
            await File.WriteAllTextAsync(keyFile, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        ApiKey = (await File.ReadAllTextAsync(keyFile)).Trim();
        Addresses = string.Join("  |  ", Dns.GetHostEntry(Dns.GetHostName()).AddressList
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
            .Select(a => $"http://{a}:{Port}"));

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls($"http://0.0.0.0:{Port}");
        var app = builder.Build();
        app.MapGet("/health", () => Results.Ok(new { service = "CreativeAccountantSync", version = 1 }));
        app.MapGet("/sync", (HttpRequest request) =>
        {
            if (!Authorized(request)) return (IResult)Results.Unauthorized();
            return Results.Json(store.ExportData());
        });
        app.MapGet("/ledger-sync", (HttpRequest request) =>
        {
            if (!Authorized(request)) return (IResult)Results.Unauthorized();
            return Results.Json(ledgerStore.ExportData());
        });
        app.MapPost("/ledger-sync", async (HttpRequest request) =>
        {
            if (!Authorized(request)) return (IResult)Results.Unauthorized();
            var data = await request.ReadFromJsonAsync<AccountingLedgerData>();
            if (data is null) return (IResult)Results.BadRequest("Invalid ledger sync payload");
            var count = ledgerStore.MergeData(data);
            return Results.Ok(new { mergedVouchers = count });
        });
        app.MapPost("/sync", async (HttpRequest request) =>
        {
            if (!Authorized(request)) return Results.Unauthorized();
            var data = await request.ReadFromJsonAsync<AccountingData>();
            if (data is null) return (IResult)Results.BadRequest("Invalid sync payload");
            var count = store.MergeData(data);
            return Results.Ok(new { addedEntries = count });
        });
        await app.StartAsync();
    }

    private static bool Authorized(HttpRequest request) =>
        request.Headers.TryGetValue("X-Sync-Key", out var value) &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(value.ToString()), Encoding.UTF8.GetBytes(ApiKey));
}