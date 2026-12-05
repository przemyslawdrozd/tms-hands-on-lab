using Microsoft.Data.Sqlite;

namespace Tms.Infrastructure.Persistence;

public static class SqliteConnectionStringResolver
{
    /// <summary>
    /// Resolves a relative SQLite <c>Data Source</c> against <paramref name="basePath"/> (the API content root)
    /// and makes sure the target directory exists. In-memory data sources are returned unchanged.
    /// </summary>
    public static string Resolve(string connectionString, string basePath)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        var dataSource = builder.DataSource;

        if (string.IsNullOrWhiteSpace(dataSource)
            || dataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase)
            || builder.Mode == SqliteOpenMode.Memory)
        {
            return builder.ToString();
        }

        if (!Path.IsPathRooted(dataSource))
        {
            dataSource = Path.GetFullPath(Path.Combine(basePath, dataSource));
            builder.DataSource = dataSource;
        }

        var directory = Path.GetDirectoryName(dataSource);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        return builder.ToString();
    }
}
