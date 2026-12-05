using Microsoft.EntityFrameworkCore;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Interfaces;
using Tms.Core.Models;

namespace Tms.Core.Services;

public class DashboardService(ITmsDbContext db)
{
    public const int RecentOrdersCount = 5;

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var statusCounts = await db.TransportOrders.AsNoTracking()
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        int CountOf(TransportOrderStatus status) => statusCounts.FirstOrDefault(c => c.Status == status)?.Count ?? 0;

        var activeShipments = await db.Shipments.CountAsync(s => s.Status == ShipmentStatus.InTransit, cancellationToken);
        var deliveredShipments = await db.Shipments.CountAsync(s => s.Status == ShipmentStatus.Delivered, cancellationToken);
        var availableVehicles = await db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Available, cancellationToken);

        // EF Core SQLite cannot SUM decimals server-side; aggregate in memory.
        var totalCosts = (await db.Settlements.AsNoTracking().Select(s => s.TotalCost).ToListAsync(cancellationToken)).Sum();

        var recent = await db.TransportOrders.AsNoTracking().WithDetails()
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Take(RecentOrdersCount)
            .ToListAsync(cancellationToken);

        return new DashboardSummaryDto
        {
            TotalTransportOrders = statusCounts.Sum(c => c.Count),
            DraftOrders = CountOf(TransportOrderStatus.Draft),
            ApprovedOrders = CountOf(TransportOrderStatus.Approved),
            ActiveShipments = activeShipments,
            DeliveredShipments = deliveredShipments,
            AvailableVehicles = availableVehicles,
            TotalTransportCosts = totalCosts,
            Currency = Settlement.DefaultCurrency,
            RecentTransportOrders = recent.Select(o => o.ToDto()).ToList(),
        };
    }
}
