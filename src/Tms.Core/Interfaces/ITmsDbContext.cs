using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Tms.Core.Models;

namespace Tms.Core.Interfaces;

/// <summary>
/// Persistence boundary used by the business services (no generic repository on top of EF Core).
/// </summary>
public interface ITmsDbContext
{
    DbSet<TransportOrder> TransportOrders { get; }

    DbSet<Vehicle> Vehicles { get; }

    DbSet<VehicleReservation> VehicleReservations { get; }

    DbSet<Shipment> Shipments { get; }

    DbSet<TrackingEvent> TrackingEvents { get; }

    DbSet<DelayAlert> DelayAlerts { get; }

    DbSet<Settlement> Settlements { get; }

    DbSet<AdditionalCharge> AdditionalCharges { get; }

    DbSet<FreightRate> FreightRates { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Begins a database transaction for multi-entity operations.</summary>
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
