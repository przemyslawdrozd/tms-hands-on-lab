using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Tms.Infrastructure.Persistence;

namespace Tms.UnitTests.TestSupport;

/// <summary>
/// Real SQLite in-memory database (kept alive by an open connection) with all migrations applied,
/// including the reservation overlap triggers. Each <see cref="CreateContext"/> call returns a fresh context
/// so that arrange / act / assert never share the change tracker.
/// </summary>
public sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly List<TmsDbContext> _contexts = [];

    public SqliteTestDatabase()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        using var context = new TmsDbContext(BuildOptions());
        context.Database.Migrate();
    }

    public TmsDbContext CreateContext()
    {
        var context = new TmsDbContext(BuildOptions());
        _contexts.Add(context);
        return context;
    }

    public async Task SeedAsync(params object[] entities)
    {
        await using var context = new TmsDbContext(BuildOptions());
        context.AddRange(entities);
        await context.SaveChangesAsync();
    }

    public void Dispose()
    {
        foreach (var context in _contexts)
        {
            context.Dispose();
        }

        _connection.Dispose();
    }

    private DbContextOptions<TmsDbContext> BuildOptions() =>
        new DbContextOptionsBuilder<TmsDbContext>().UseSqlite(_connection).Options;
}
