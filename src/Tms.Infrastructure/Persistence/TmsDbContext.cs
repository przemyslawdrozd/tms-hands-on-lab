using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Tms.Core.Interfaces;
using Tms.Core.Models;

namespace Tms.Infrastructure.Persistence;

public class TmsDbContext(DbContextOptions<TmsDbContext> options) : DbContext(options), ITmsDbContext
{
    public DbSet<TransportOrder> TransportOrders => Set<TransportOrder>();

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();

    public DbSet<VehicleReservation> VehicleReservations => Set<VehicleReservation>();

    public DbSet<Shipment> Shipments => Set<Shipment>();

    public DbSet<TrackingEvent> TrackingEvents => Set<TrackingEvent>();

    public DbSet<DelayAlert> DelayAlerts => Set<DelayAlert>();

    public DbSet<Settlement> Settlements => Set<Settlement>();

    public DbSet<AdditionalCharge> AdditionalCharges => Set<AdditionalCharge>();

    public DbSet<FreightRate> FreightRates => Set<FreightRate>();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        Database.BeginTransactionAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TmsDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite has no time zone support: all timestamps are stored and returned as UTC.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }
}
