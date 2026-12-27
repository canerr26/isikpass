using System.Net.Http.Json;
using IsikPass.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace IsikPass.Api.Tests.Api;

// The real app on a throw-away SQLite file with a controllable clock.
public sealed class TestApp(IDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    public static readonly DateTimeOffset Start = new(2026, 5, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly string folder = Path.Combine(Path.GetTempPath(), "isikpass-tests", Guid.NewGuid().ToString("N"));

    public FakeTimeProvider Time { get; } = new(Start);

    public DateTime Now => Time.GetUtcNow().UtcDateTime;

    public string ReceiptFolder => Path.Combine(folder, "receipts");
    public string ImageFolder => Path.Combine(folder, "event-images");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("IsikPass:ConnectionString", $"Data Source={Path.Combine(folder, "test.db")}");
        builder.UseSetting("IsikPass:ReceiptFolder", ReceiptFolder);
        builder.UseSetting("IsikPass:EventImageFolder", ImageFolder);
        builder.UseSetting("IsikPass:LoginAttemptsPerMinute", "1000");
        builder.UseSetting("IsikPass:ExpiryInterval", "00:00:00"); // tests run expiry on purpose
        builder.UseSetting("IsikPass:OcrCommand", ""); // no OCR program, unless a test sets one
        foreach (var (key, value) in settings ?? new Dictionary<string, string>()) builder.UseSetting(key, value);
        builder.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(Time));
    }

    // A client that sends the anti-CSRF header like the web client does.
    public HttpClient Client()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Requested-With", "IsikPass");
        return client;
    }

    public async Task<HttpClient> LoginAs(string email)
    {
        var client = Client();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email, password = TestData.Password });
        res.EnsureSuccessStatusCode();
        return client;
    }

    public async Task<T> Db<T>(Func<AppDb, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<AppDb>());
    }

    public Task Db(Func<AppDb, Task> work) => Db(async db => { await work(db); return true; });

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }
}
