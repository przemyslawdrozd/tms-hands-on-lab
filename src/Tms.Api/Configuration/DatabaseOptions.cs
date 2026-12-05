namespace Tms.Api.Configuration;

/// <summary>Binds the <c>Database</c> configuration section.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    public const string ConnectionStringName = "Tms";

    /// <summary>Apply migrations (and seed, see <see cref="Seed"/>) when the API starts. Default: true.</summary>
    public bool InitializeOnStartup { get; set; } = true;

    /// <summary>Insert the deterministic seed data during initialization. Default: true.</summary>
    public bool Seed { get; set; } = true;
}
