using Tms.Api.Configuration;

const string InitDbArgument = "--init-db";
var initDbOnly = args.Contains(InitDbArgument, StringComparer.OrdinalIgnoreCase);

var builder = WebApplication.CreateBuilder(
    args.Where(a => !string.Equals(a, InitDbArgument, StringComparison.OrdinalIgnoreCase)).ToArray());

builder.Services
    .AddTmsPersistence()
    .AddTmsBusinessServices()
    .AddTmsApi();

var app = builder.Build();

var databaseOptions = app.Configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();

if (initDbOnly)
{
    // `dotnet run --project src/Tms.Api -- --init-db`: migrate + seed, then exit (used by scripts).
    await app.Services.InitializeTmsDatabaseAsync(databaseOptions.Seed);
    app.Logger.LogInformation("Database initialized ({InitDbArgument}); exiting", InitDbArgument);
    return;
}

if (databaseOptions.InitializeOnStartup)
{
    await app.Services.InitializeTmsDatabaseAsync(databaseOptions.Seed);
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseCors(ApiConfiguration.DevelopmentCorsPolicy);
}

app.MapControllers();
app.MapTmsHealthChecks();

await app.RunAsync();

/// <summary>Entry point; public partial for <c>WebApplicationFactory&lt;Program&gt;</c> in integration tests.</summary>
public partial class Program;
