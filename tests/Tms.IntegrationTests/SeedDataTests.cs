using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tms.Api.Configuration;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Models;
using Tms.Infrastructure.Seed;
using Tms.IntegrationTests.Infrastructure;

namespace Tms.IntegrationTests;

/// <summary>
/// Seed data content (plan section 7), cross-entity consistency and idempotency.
/// Database: <b>seeded</b> and owned exclusively by this class; no test here modifies business data, so all tests
/// can assert the exact seeded state.
/// </summary>
public sealed class SeedDataTests(SeededTmsApiFactory factory) : IClassFixture<SeededTmsApiFactory>
{
    [Fact]
    public async Task Seed_HasExpectedCounts()
    {
        await using var db = factory.CreateDbContext();

        Assert.Equal(12, await db.Vehicles.CountAsync());
        Assert.Equal(20, await db.TransportOrders.CountAsync());
        Assert.Equal(13, await db.VehicleReservations.CountAsync());
        Assert.Equal(10, await db.Shipments.CountAsync());
        Assert.True(await db.TrackingEvents.CountAsync() >= 20);
        Assert.Equal(3, await db.Settlements.CountAsync());
        Assert.Equal(4, await db.AdditionalCharges.CountAsync());
        Assert.Equal(4, await db.FreightRates.CountAsync());
        Assert.Equal(
            Enum.GetValues<VehicleType>().Order(),
            (await db.FreightRates.Select(r => r.VehicleType).ToListAsync()).Order());
        Assert.All(await db.FreightRates.ToListAsync(), r => Assert.Equal("PLN", r.Currency));
    }

    [Fact]
    public async Task Seed_HasExpectedStatusDistribution()
    {
        await using var db = factory.CreateDbContext();

        var vehicles = await CountByAsync(db.Vehicles, v => v.Status);
        Assert.Equal(3, vehicles.GetValueOrDefault(VehicleStatus.Available));
        Assert.Equal(2, vehicles.GetValueOrDefault(VehicleStatus.Reserved));
        Assert.Equal(5, vehicles.GetValueOrDefault(VehicleStatus.InTransit));
        Assert.Equal(1, vehicles.GetValueOrDefault(VehicleStatus.Maintenance));
        Assert.Equal(1, vehicles.GetValueOrDefault(VehicleStatus.OutOfService));

        var orders = await CountByAsync(db.TransportOrders, o => o.Status);
        Assert.Equal(3, orders.GetValueOrDefault(TransportOrderStatus.Draft));
        Assert.Equal(3, orders.GetValueOrDefault(TransportOrderStatus.Approved));
        Assert.Equal(2, orders.GetValueOrDefault(TransportOrderStatus.Assigned));
        Assert.Equal(5, orders.GetValueOrDefault(TransportOrderStatus.InTransit));
        Assert.Equal(2, orders.GetValueOrDefault(TransportOrderStatus.Delivered));
        Assert.Equal(3, orders.GetValueOrDefault(TransportOrderStatus.Settled));
        Assert.Equal(2, orders.GetValueOrDefault(TransportOrderStatus.Cancelled));

        var shipments = await CountByAsync(db.Shipments, s => s.Status);
        Assert.Equal(5, shipments.GetValueOrDefault(ShipmentStatus.InTransit));
        Assert.Equal(5, shipments.GetValueOrDefault(ShipmentStatus.Delivered));

        var reservations = await CountByAsync(db.VehicleReservations, r => r.Status);
        Assert.Equal(7, reservations.GetValueOrDefault(ReservationStatus.Active));
        Assert.Equal(5, reservations.GetValueOrDefault(ReservationStatus.Completed));
        Assert.Equal(1, reservations.GetValueOrDefault(ReservationStatus.Released));
    }

    [Fact]
    public async Task Seed_ContainsDemoVehiclesForCapacityRule()
    {
        await using var db = factory.CreateDbContext();
        var available = await db.Vehicles.AsNoTracking().Where(v => v.Status == VehicleStatus.Available).ToListAsync();

        Assert.Contains(available, v => v.VehicleType == VehicleType.Van && v.MaxCapacityKg <= 1200m);
        Assert.Contains(available, v => v.MaxCapacityKg == 24000m);
        var approved = await db.TransportOrders.AsNoTracking().Where(o => o.Status == TransportOrderStatus.Approved).ToListAsync();
        Assert.Contains(approved, o => o.CargoWeightKg > available.Where(v => v.MaxCapacityKg < 24000m).Max(v => v.MaxCapacityKg));
    }

    [Fact]
    public async Task Seed_OrderStatusesAreConsistentWithShipmentsReservationsAndSettlements()
    {
        await using var db = factory.CreateDbContext();
        var orders = await db.TransportOrders.AsNoTracking()
            .Include(o => o.AssignedVehicle)
            .Include(o => o.Shipment).ThenInclude(s => s!.TrackingEvents)
            .Include(o => o.Settlement)
            .Include(o => o.Reservations)
            .ToListAsync();

        foreach (var order in orders)
        {
            var context = $"{order.OrderNumber} ({order.Status})";
            Assert.True(order.PlannedDeliveryDate > order.PlannedPickupDate, context);
            Assert.True(order.CargoWeightKg > 0 && order.DistanceKm > 0, context);
            Assert.All(order.Reservations, r =>
            {
                Assert.Equal(order.PlannedPickupDate, r.StartsAt);
                Assert.Equal(order.PlannedDeliveryDate, r.EndsAt);
            });
            var active = order.Reservations.Where(r => r.Status == ReservationStatus.Active).ToList();

            switch (order.Status)
            {
                case TransportOrderStatus.Draft or TransportOrderStatus.Approved:
                    Assert.Null(order.AssignedVehicleId);
                    Assert.Empty(order.Reservations);
                    Assert.Null(order.Shipment);
                    Assert.Null(order.Settlement);
                    break;

                case TransportOrderStatus.Assigned:
                    Assert.Equal(order.AssignedVehicleId, Assert.Single(active).VehicleId);
                    Assert.Equal(VehicleStatus.Reserved, order.AssignedVehicle!.Status);
                    Assert.True(order.CargoWeightKg <= order.AssignedVehicle.MaxCapacityKg, context);
                    Assert.Null(order.Shipment);
                    Assert.Null(order.Settlement);
                    break;

                case TransportOrderStatus.InTransit:
                    Assert.Equal(order.AssignedVehicleId, Assert.Single(active).VehicleId);
                    Assert.Equal(VehicleStatus.InTransit, order.AssignedVehicle!.Status);
                    Assert.Equal(ShipmentStatus.InTransit, order.Shipment!.Status);
                    Assert.Equal(order.AssignedVehicleId, order.Shipment.VehicleId);
                    Assert.Null(order.Shipment.DeliveredAt);
                    Assert.Contains(order.Shipment.TrackingEvents, e => e.EventType == TrackingEventType.ShipmentStarted);
                    Assert.DoesNotContain(order.Shipment.TrackingEvents, e => e.EventType == TrackingEventType.ShipmentDelivered);
                    Assert.Null(order.Settlement);
                    break;

                case TransportOrderStatus.Delivered or TransportOrderStatus.Settled:
                    Assert.Empty(active);
                    Assert.Equal(ReservationStatus.Completed, Assert.Single(order.Reservations).Status);
                    Assert.Equal(ShipmentStatus.Delivered, order.Shipment!.Status);
                    Assert.NotNull(order.Shipment.DeliveredAt);
                    Assert.True(order.Shipment.DeliveredAt > order.Shipment.StartedAt, context);
                    Assert.Contains(order.Shipment.TrackingEvents, e => e.EventType == TrackingEventType.ShipmentStarted);
                    Assert.Contains(order.Shipment.TrackingEvents, e => e.EventType == TrackingEventType.ShipmentDelivered);
                    if (order.Status == TransportOrderStatus.Settled)
                    {
                        Assert.NotNull(order.Settlement);
                    }
                    else
                    {
                        Assert.Null(order.Settlement);
                    }

                    break;

                case TransportOrderStatus.Cancelled:
                    Assert.Empty(active);
                    Assert.All(order.Reservations, r =>
                    {
                        Assert.Equal(ReservationStatus.Released, r.Status);
                        Assert.NotNull(r.ReleasedAt);
                    });
                    Assert.Null(order.Shipment);
                    Assert.Null(order.Settlement);
                    break;
            }
        }

        Assert.Contains(orders, o => o.Status == TransportOrderStatus.Cancelled && o.Reservations.Count == 1);
    }

    [Fact]
    public async Task Seed_VehicleStatusesMatchReservationsAndShipments()
    {
        await using var db = factory.CreateDbContext();
        var vehicles = await db.Vehicles.AsNoTracking().Include(v => v.Reservations).ToListAsync();
        var inTransitShipmentVehicleIds = await db.Shipments.AsNoTracking()
            .Where(s => s.Status == ShipmentStatus.InTransit).Select(s => s.VehicleId).ToListAsync();

        Assert.Equal(inTransitShipmentVehicleIds.Count, inTransitShipmentVehicleIds.Distinct().Count());
        foreach (var vehicle in vehicles)
        {
            var active = vehicle.Reservations.Where(r => r.Status == ReservationStatus.Active).ToList();
            switch (vehicle.Status)
            {
                case VehicleStatus.InTransit:
                    Assert.Contains(vehicle.Id, inTransitShipmentVehicleIds);
                    Assert.NotEmpty(active);
                    break;
                case VehicleStatus.Reserved:
                    Assert.DoesNotContain(vehicle.Id, inTransitShipmentVehicleIds);
                    Assert.NotEmpty(active);
                    break;
                default:
                    Assert.DoesNotContain(vehicle.Id, inTransitShipmentVehicleIds);
                    Assert.Empty(active);
                    break;
            }

            // BR-003: no overlapping active reservations per vehicle.
            foreach (var a in active)
            {
                Assert.DoesNotContain(active, b => b.Id != a.Id && VehicleReservation.Overlaps(a.StartsAt, a.EndsAt, b.StartsAt, b.EndsAt));
            }
        }
    }

    [Fact]
    public async Task Seed_SettlementCostsFollowRoundingRules()
    {
        await using var db = factory.CreateDbContext();
        var settlements = await db.Settlements.AsNoTracking()
            .Include(s => s.AdditionalCharges).Include(s => s.TransportOrder)
            .ToListAsync();

        foreach (var s in settlements)
        {
            Assert.Equal(s.TransportOrder!.DistanceKm, s.DistanceKm);
            Assert.Equal(Settlement.RoundMoney(s.DistanceKm * s.RatePerKm), s.BaseCost);
            Assert.NotEmpty(s.AdditionalCharges);
            Assert.Equal(s.AdditionalCharges.Sum(c => c.Amount), s.AdditionalChargesTotal);
            Assert.Equal(s.BaseCost + s.AdditionalChargesTotal, s.TotalCost);
            Assert.Equal("PLN", s.Currency);
        }

        // 345×5.60+150 = 2082.00; 300×4.10+85.50+120 = 1435.50; 80×6.40+60 = 572.00.
        Assert.Equal(4089.50m, settlements.Sum(s => s.TotalCost));
    }

    [Fact]
    public async Task Seed_DashboardSummaryMatchesSeed()
    {
        var dashboard = await new TmsApiClient(factory.CreateClient()).GetDashboardAsync();

        Assert.Equal(20, dashboard.TotalTransportOrders);
        Assert.Equal(3, dashboard.DraftOrders);
        Assert.Equal(3, dashboard.ApprovedOrders);
        Assert.Equal(5, dashboard.ActiveShipments);
        Assert.Equal(5, dashboard.DeliveredShipments);
        Assert.Equal(3, dashboard.AvailableVehicles);
        Assert.Equal(4089.50m, dashboard.TotalTransportCosts);
        Assert.Equal("PLN", dashboard.Currency);
        Assert.Equal(5, dashboard.RecentTransportOrders.Count);
        Assert.Equal(
            dashboard.RecentTransportOrders.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Select(o => o.Id),
            dashboard.RecentTransportOrders.Select(o => o.Id));
    }

    [Fact]
    public async Task Seed_ApiListsMatchDatabase()
    {
        var api = new TmsApiClient(factory.CreateClient());

        Assert.Equal(20, (await api.GetAsync<List<TransportOrderDto>>("/api/transport-orders")).Count);
        Assert.Equal(5, (await api.GetAsync<List<TransportOrderDto>>("/api/transport-orders?status=InTransit")).Count);
        Assert.Equal(12, (await api.GetAsync<List<VehicleDto>>("/api/vehicles")).Count);
        Assert.Equal(3, (await api.GetAsync<List<VehicleDto>>("/api/vehicles?status=Available")).Count);
        Assert.Equal(5, (await api.GetAsync<List<ShipmentDto>>("/api/shipments?status=Delivered")).Count);
        Assert.Equal(3, (await api.GetAsync<List<SettlementDto>>("/api/settlements")).Count);
    }

    [Fact]
    public async Task Seed_IsIdempotent_WhenInitializationRunsAgain()
    {
        var before = await SnapshotCountsAsync();

        await factory.Services.InitializeTmsDatabaseAsync(seed: true);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            Assert.False(await scope.ServiceProvider.GetRequiredService<TmsDataSeeder>().SeedAsync());
        }

        // Simulated API restart against the same database file: startup migrates and seeds again.
        await using (var restarted = new ExistingDatabaseTmsApiFactory(factory.DatabasePath) { DeleteDatabaseOnDispose = false })
        {
            var dashboard = await new TmsApiClient(restarted.CreateClient()).GetDashboardAsync();
            Assert.Equal(20, dashboard.TotalTransportOrders);
        }

        Assert.Equal(before, await SnapshotCountsAsync());
    }

    private async Task<string> SnapshotCountsAsync()
    {
        await using var db = factory.CreateDbContext();
        return string.Join(
            ",",
            await db.Vehicles.CountAsync(),
            await db.TransportOrders.CountAsync(),
            await db.VehicleReservations.CountAsync(),
            await db.Shipments.CountAsync(),
            await db.TrackingEvents.CountAsync(),
            await db.Settlements.CountAsync(),
            await db.AdditionalCharges.CountAsync(),
            await db.FreightRates.CountAsync());
    }

    private static async Task<Dictionary<TKey, int>> CountByAsync<TEntity, TKey>(
        IQueryable<TEntity> source,
        Func<TEntity, TKey> key)
        where TEntity : class
        where TKey : notnull =>
        (await source.AsNoTracking().ToListAsync()).GroupBy(key).ToDictionary(g => g.Key, g => g.Count());
}


