using Microsoft.EntityFrameworkCore;
using Tms.Core.Enums;
using Tms.Core.Interfaces;
using Tms.Core.Models;

namespace Tms.Core.Services;

internal static class QueryExtensions
{
    public static IQueryable<TransportOrder> WithDetails(this IQueryable<TransportOrder> orders) =>
        orders
            .Include(o => o.AssignedVehicle)
            .Include(o => o.Shipment)
            .Include(o => o.Settlement);

    public static IQueryable<Shipment> WithDetails(this IQueryable<Shipment> shipments) =>
        shipments
            .Include(s => s.TransportOrder)
            .Include(s => s.Vehicle)
            .Include(s => s.TrackingEvents);

    public static IQueryable<Settlement> WithDetails(this IQueryable<Settlement> settlements) =>
        settlements
            .Include(s => s.TransportOrder)
            .Include(s => s.AdditionalCharges);

    public static Task<bool> HasOtherActiveReservationsAsync(
        this ITmsDbContext db,
        int vehicleId,
        int excludedReservationId,
        CancellationToken cancellationToken) =>
        db.VehicleReservations.AnyAsync(
            r => r.VehicleId == vehicleId && r.Status == ReservationStatus.Active && r.Id != excludedReservationId,
            cancellationToken);
}
