using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Tms.Infrastructure.Persistence;

/// <summary>Used only by <c>dotnet ef</c> (migrations); the runtime registration lives in Tms.Api.</summary>
public class TmsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<TmsDbContext>
{
    public TmsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TmsDbContext>()
            .UseSqlite("Data Source=design-time.db")
            .Options;
        return new TmsDbContext(options);
    }
}
