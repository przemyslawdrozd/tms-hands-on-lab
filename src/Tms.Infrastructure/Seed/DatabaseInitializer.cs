using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tms.Infrastructure.Persistence;

namespace Tms.Infrastructure.Seed;

/// <summary>Applies migrations and (optionally) seeds the database. Safe to run repeatedly.</summary>
public class DatabaseInitializer(TmsDbContext db, TmsDataSeeder seeder, ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(bool seed, CancellationToken cancellationToken = default)
    {
        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        logger.LogInformation(
            "Applying {PendingMigrationCount} pending migration(s) to {DataSource}",
            pending.Count, db.Database.GetDbConnection().DataSource);
        await db.Database.MigrateAsync(cancellationToken);

        if (seed)
        {
            await seeder.SeedAsync(cancellationToken);
        }
    }
}
