using Microsoft.EntityFrameworkCore;
using Tms.Core.Interfaces;
using Tms.Core.Services;
using Tms.Infrastructure.Persistence;
using Tms.Infrastructure.Seed;

namespace Tms.Api.Configuration;

public static class PersistenceConfiguration
{
    public static IServiceCollection AddTmsPersistence(this IServiceCollection services)
    {
        services.AddOptions<DatabaseOptions>().BindConfiguration(DatabaseOptions.SectionName);

        // The connection string is resolved lazily so tests can override ConnectionStrings:Tms via configuration.
        services.AddDbContext<TmsDbContext>((sp, options) =>
        {
            var configuration = sp.GetRequiredService<IConfiguration>();
            var environment = sp.GetRequiredService<IHostEnvironment>();
            var connectionString = configuration.GetConnectionString(DatabaseOptions.ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"Connection string '{DatabaseOptions.ConnectionStringName}' is not configured.");

            options.UseSqlite(SqliteConnectionStringResolver.Resolve(connectionString, environment.ContentRootPath));
        });
        services.AddScoped<ITmsDbContext>(sp => sp.GetRequiredService<TmsDbContext>());
        services.AddScoped<TmsDataSeeder>();
        services.AddScoped<DatabaseInitializer>();

        return services;
    }

    public static IServiceCollection AddTmsBusinessServices(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<TransportOrderService>();
        services.AddScoped<VehicleAssignmentService>();
        services.AddScoped<VehicleService>();
        services.AddScoped<ShipmentService>();
        services.AddScoped<DelayAlertService>();
        services.AddScoped<SettlementService>();
        services.AddScoped<DashboardService>();
        return services;
    }

    public static async Task InitializeTmsDatabaseAsync(this IServiceProvider services, bool seed)
    {
        await using var scope = services.CreateAsyncScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
        await initializer.InitializeAsync(seed);
    }
}
