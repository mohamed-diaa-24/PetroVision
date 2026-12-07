using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using PetroVision.DAL.Context;
using PetroVision.DAL.Seed;

namespace PetroVision.API.IntegrationTests.Infrastructure;

// The real API (same Program, middleware, auth, filters) on an in-memory SQLite database
// filled with the demo seed data. One instance per test class (IClassFixture).
public class PetroVisionApiFactory : WebApplicationFactory<Program>
{
    public const string ApiKey = "integration-tests-api-key";

    private readonly SqliteConnection _connection = new(
        $"Data Source=petrovision-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False");
    private int _clientCount;
    public string EvidencePath { get; } = Path.Combine(Path.GetTempPath(), "petrovision-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();

        // Not "Development": that would run the SQL Server migrations at startup.
        builder.UseEnvironment("Testing");
        builder.UseSetting("Detection:ApiKey", ApiKey);
        builder.UseSetting("Evidence:Path", EvidencePath);
        builder.UseSetting("ReverseProxy:TrustedNetworks:0", "127.0.0.0/8");
        builder.UseSetting("Logging:EventLog:LogLevel:Default", "None");
        // The seeded cameras get no heartbeats in tests: keep their health as seeded.
        builder.UseSetting("CameraHealth:OfflineAfterSeconds", "0");

        builder.ConfigureTestServices(services =>
        {
            // Replace the SQL Server registration with SQLite (EF Core 9+ keeps a configuration per provider).
            services.RemoveAll<DbContextOptions<PetroVisionDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<PetroVisionDbContext>>();
            // Keep one connection alive for storage, with separate connections for each request.
            services.AddDbContext<PetroVisionDbContext>(o => o.UseSqlite(_connection.ConnectionString));
        });
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        // TestServer has no remote address. Each client represents a different caller behind the test proxy.
        var clientId = Interlocked.Increment(ref _clientCount);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"2001:db8::{clientId:x}");
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PetroVisionDbContext>();
        db.Database.EnsureCreated();
        DbSeeder.SeedAsync(db).GetAwaiter().GetResult();

        return host;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;

        _connection.Dispose();
        try { Directory.Delete(EvidencePath, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
