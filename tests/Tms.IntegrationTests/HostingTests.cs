using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tms.Infrastructure.Persistence;
using Tms.IntegrationTests.Infrastructure;

namespace Tms.IntegrationTests;

/// <summary>
/// Hosting concerns: health check, OpenAPI document (Development only) and test database isolation.
/// Database: <b>empty</b> (migrated, no seed) — these tests do not need business data.
/// </summary>
public sealed class HostingTests(EmptyTmsApiFactory factory) : IClassFixture<EmptyTmsApiFactory>
{
    [Fact]
    public async Task Health_Returns200Healthy_IncludingDatabase()
    {
        var response = await factory.CreateClient().GetAsync("/health");

        await TmsApiClient.AssertStatusAsync(response, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", json.RootElement.GetProperty("status").GetString());
        Assert.Contains(
            json.RootElement.GetProperty("checks").EnumerateArray(),
            c => c.GetProperty("name").GetString() == "database" && c.GetProperty("status").GetString() == "Healthy");
    }

    [Fact]
    public async Task OpenApiDocument_IsServedInDevelopment()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        await TmsApiClient.AssertStatusAsync(response, HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.TryGetProperty("openapi", out _));
        var paths = json.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/transport-orders", out _));
        Assert.True(paths.TryGetProperty("/api/transport-orders/{id}/assign-vehicle", out _));
        Assert.True(paths.TryGetProperty("/api/dashboard/summary", out _));
    }

    [Fact]
    public async Task OpenApiDocument_IsNotServedOutsideDevelopment()
    {
        await using var production = new EmptyTmsApiFactory { EnvironmentName = Environments.Production };

        var response = await production.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await TmsApiClient.AssertStatusAsync(await production.CreateClient().GetAsync("/health"), HttpStatusCode.OK);
    }

    [Fact]
    public void Api_UsesIsolatedTestDatabaseFile()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TmsDbContext>();
        var dataSource = Path.GetFullPath(db.Database.GetDbConnection().DataSource);

        Assert.Equal(Path.GetFullPath(factory.DatabasePath), dataSource, ignoreCase: true);
        Assert.DoesNotContain("App_Data", dataSource, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(factory.DatabasePath));
    }
}

