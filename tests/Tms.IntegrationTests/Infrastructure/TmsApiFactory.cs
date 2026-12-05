using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Tms.Infrastructure.Persistence;

namespace Tms.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API (<see cref="Program"/>) against an isolated SQLite <b>file</b> database.
/// Every factory instance gets its own uniquely named file under the test output directory
/// (<c>bin/.../TestDatabases/tms-it-{guid}.db</c>) — never <c>src/Tms.Api/App_Data/tms-lab.db</c>.
/// The real startup path runs (<c>Database:InitializeOnStartup=true</c> → <c>Database.Migrate()</c>), so the BR-003
/// trigger and unique indexes exist exactly as in production. <c>Database:Seed</c> decides whether the deterministic
/// seed data is loaded. The file (and its -wal/-shm/-journal siblings) is deleted on dispose.
/// </summary>
public abstract class TmsApiFactory : WebApplicationFactory<Program>
{
    private bool _databaseDeleted;

    protected TmsApiFactory(bool seed, string? databasePath = null)
    {
        Seed = seed;
        if (databasePath is null)
        {
            var directory = Path.Combine(AppContext.BaseDirectory, "TestDatabases");
            Directory.CreateDirectory(directory);
            databasePath = Path.Combine(directory, $"tms-it-{Guid.NewGuid():N}.db");
        }

        DatabasePath = databasePath;
        ConnectionString = new SqliteConnectionStringBuilder { DataSource = DatabasePath }.ToString();
    }

    public bool Seed { get; }

    public string DatabasePath { get; }

    public string ConnectionString { get; }

    /// <summary>When false, the database file is left in place on dispose (used to simulate an API restart).</summary>
    public bool DeleteDatabaseOnDispose { get; init; } = true;

    public string EnvironmentName { get; init; } = Environments.Development;

    /// <summary>A brand-new DbContext (independent of the API's DI scope) to re-read what was really persisted.</summary>
    public TmsDbContext CreateDbContext()
    {
        EnsureStarted();
        var options = new DbContextOptionsBuilder<TmsDbContext>().UseSqlite(ConnectionString).Options;
        return new TmsDbContext(options);
    }

    /// <summary>Starts the host (which migrates and optionally seeds the database).</summary>
    public void EnsureStarted() => _ = Server;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Tms"] = ConnectionString,
                ["Database:InitializeOnStartup"] = "true",
                ["Database:Seed"] = Seed ? "true" : "false",
            }));
        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (DeleteDatabaseOnDispose)
        {
            DeleteDatabase();
        }

        GC.SuppressFinalize(this);
    }

    public void DeleteDatabase()
    {
        if (_databaseDeleted)
        {
            return;
        }

        _databaseDeleted = true;
        SqliteConnection.ClearAllPools();

        foreach (var file in new[] { DatabasePath, DatabasePath + "-wal", DatabasePath + "-shm", DatabasePath + "-journal" })
        {
            for (var attempt = 1; File.Exists(file); attempt++)
            {
                try
                {
                    File.Delete(file);
                }
                catch (IOException) when (attempt < 10)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    SqliteConnection.ClearAllPools();
                    Thread.Sleep(100);
                }
            }
        }
    }
}

/// <summary>Migrated database with the deterministic seed data (plan section 7).</summary>
public sealed class SeededTmsApiFactory : TmsApiFactory
{
    public SeededTmsApiFactory()
        : base(seed: true)
    {
    }

}

/// <summary>Seeded factory pointing at an existing database file (simulates an API restart); not a class fixture.</summary>
public sealed class ExistingDatabaseTmsApiFactory(string databasePath) : TmsApiFactory(seed: true, databasePath);

/// <summary>Migrated but empty database (no vehicles, orders or freight rates).</summary>
public sealed class EmptyTmsApiFactory : TmsApiFactory
{
    public EmptyTmsApiFactory()
        : base(seed: false)
    {
    }
}

