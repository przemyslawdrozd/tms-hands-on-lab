using System.Net;
using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.IntegrationTests.Infrastructure;

namespace Tms.IntegrationTests;

/// <summary>
/// Individual lifecycle steps through the HTTP API, verified by re-reading SQLite through a fresh DbContext.
/// Database: <b>seeded</b> (freight rates are needed for default settlement rates). Every test creates its own vehicle
/// and orders, so tests do not depend on each other or on the seeded rows they share the database with.
/// </summary>
public sealed class TransportOrderLifecycleTests(SeededTmsApiFactory factory) : IClassFixture<SeededTmsApiFactory>
{
    private static readonly DateTime Pickup = TmsApiClient.PlanningBase;
    private static readonly DateTime Delivery = TmsApiClient.PlanningBase.AddDays(1);

    private readonly TmsApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task CreateOrder_Returns201WithLocation_AndPersistsDraftOrder()
    {
        var request = TmsApiClient.OrderRequest(Pickup, Delivery, cargoWeightKg: 1234.5m, distanceKm: 321.25m);

        var response = await _api.PostAsync("/api/transport-orders", request);

        var created = await TmsApiClient.ReadAsync<TransportOrderDto>(response, HttpStatusCode.Created);
        Assert.NotNull(response.Headers.Location);
        Assert.EndsWith($"/api/transport-orders/{created.Id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(TransportOrderStatus.Draft, created.Status);
        Assert.Matches(@"^TO-\d{4}-\d{4}$", created.OrderNumber);

        var viaLocation = await _api.GetAsync<TransportOrderDto>(response.Headers.Location.ToString());
        Assert.Equal(created.Id, viaLocation.Id);
        Assert.Equal(created.OrderNumber, viaLocation.OrderNumber);

        await using var db = factory.CreateDbContext();
        var stored = await db.TransportOrders.AsNoTracking().SingleAsync(o => o.Id == created.Id);
        Assert.Equal(created.OrderNumber, stored.OrderNumber);
        Assert.Equal(TransportOrderStatus.Draft, stored.Status);
        Assert.Equal(request.CustomerName, stored.CustomerName);
        Assert.Equal(request.Origin, stored.Origin);
        Assert.Equal(request.Destination, stored.Destination);
        Assert.Equal(1234.5m, stored.CargoWeightKg);
        Assert.Equal(321.25m, stored.DistanceKm);
        Assert.Equal(Pickup, stored.PlannedPickupDate);
        Assert.Equal(Delivery, stored.PlannedDeliveryDate);
        Assert.Equal(DateTimeKind.Utc, stored.PlannedPickupDate.Kind);
        Assert.Null(stored.AssignedVehicleId);
    }

    [Fact]
    public async Task Approve_MovesDraftToApproved()
    {
        var order = await _api.CreateOrderAsync(Pickup, Delivery);

        var approved = await _api.ApproveAsync(order.Id);

        Assert.Equal(TransportOrderStatus.Approved, approved.Status);
        await using var db = factory.CreateDbContext();
        Assert.Equal(TransportOrderStatus.Approved, (await db.TransportOrders.SingleAsync(o => o.Id == order.Id)).Status);
    }

    [Fact]
    public async Task AssignVehicle_PersistsActiveReservation_AndUpdatesStatuses()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var order = await _api.CreateApprovedOrderAsync(Pickup, Delivery);
        int versionBefore;
        await using (var before = factory.CreateDbContext())
        {
            versionBefore = (await before.Vehicles.SingleAsync(v => v.Id == vehicle.Id)).Version;
        }

        var assigned = await _api.AssignAsync(order.Id, vehicle.Id);

        Assert.Equal(TransportOrderStatus.Assigned, assigned.Status);
        Assert.Equal(vehicle.Id, assigned.AssignedVehicleId);
        Assert.Equal(vehicle.RegistrationNumber, assigned.AssignedVehicleRegistration);

        await using var db = factory.CreateDbContext();
        var reservation = await db.VehicleReservations.AsNoTracking().SingleAsync(r => r.TransportOrderId == order.Id);
        Assert.Equal(vehicle.Id, reservation.VehicleId);
        Assert.Equal(ReservationStatus.Active, reservation.Status);
        Assert.Equal(Pickup, reservation.StartsAt);
        Assert.Equal(Delivery, reservation.EndsAt);
        Assert.Null(reservation.ReleasedAt);

        var storedOrder = await db.TransportOrders.AsNoTracking().SingleAsync(o => o.Id == order.Id);
        Assert.Equal(TransportOrderStatus.Assigned, storedOrder.Status);
        Assert.Equal(vehicle.Id, storedOrder.AssignedVehicleId);

        var storedVehicle = await db.Vehicles.AsNoTracking().SingleAsync(v => v.Id == vehicle.Id);
        Assert.Equal(VehicleStatus.Reserved, storedVehicle.Status);
        Assert.Equal(versionBefore + 1, storedVehicle.Version);

        var reservations = await _api.GetAsync<List<VehicleReservationDto>>($"/api/vehicles/{vehicle.Id}/reservations");
        var dto = Assert.Single(reservations);
        Assert.Equal(order.OrderNumber, dto.OrderNumber);
        Assert.Equal(ReservationStatus.Active, dto.Status);
    }

    [Fact]
    public async Task AssignVehicle_OverlappingPeriod_Returns409_AndKeepsSingleReservation()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var first = await _api.CreateApprovedOrderAsync(Pickup, Delivery);
        var overlapping = await _api.CreateApprovedOrderAsync(Pickup.AddHours(12), Delivery.AddHours(12));
        await _api.AssignAsync(first.Id, vehicle.Id);

        var response = await _api.AssignRawAsync(overlapping.Id, vehicle.Id);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict, BusinessRuleIds.NoOverlappingReservations);
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.VehicleReservations.CountAsync(r => r.VehicleId == vehicle.Id));
        Assert.False(await db.VehicleReservations.AnyAsync(r => r.TransportOrderId == overlapping.Id));
        var rejected = await db.TransportOrders.AsNoTracking().SingleAsync(o => o.Id == overlapping.Id);
        Assert.Equal(TransportOrderStatus.Approved, rejected.Status);
        Assert.Null(rejected.AssignedVehicleId);
    }

    [Fact]
    public async Task AssignVehicle_TouchingBoundary_IsAllowed()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var first = await _api.CreateApprovedOrderAsync(Pickup, Delivery);
        var before = await _api.CreateApprovedOrderAsync(Pickup.AddDays(-1), Pickup);
        var after = await _api.CreateApprovedOrderAsync(Delivery, Delivery.AddDays(1));

        await _api.AssignAsync(first.Id, vehicle.Id);
        await _api.AssignAsync(after.Id, vehicle.Id);
        await _api.AssignAsync(before.Id, vehicle.Id);

        await using var db = factory.CreateDbContext();
        var active = await db.VehicleReservations.AsNoTracking()
            .Where(r => r.VehicleId == vehicle.Id && r.Status == ReservationStatus.Active)
            .ToListAsync();
        Assert.Equal(3, active.Count);
        Assert.Contains(active, r => r.TransportOrderId == after.Id && r.StartsAt == Delivery);
        Assert.Contains(active, r => r.TransportOrderId == before.Id && r.EndsAt == Pickup);
    }

    [Fact]
    public async Task StartShipment_CreatesShipmentAndStartedEvent()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var order = await _api.CreateApprovedOrderAsync(Pickup, Delivery);
        await _api.AssignAsync(order.Id, vehicle.Id);

        var response = await _api.StartShipmentRawAsync(order.Id);

        var shipment = await TmsApiClient.ReadAsync<ShipmentDto>(response, HttpStatusCode.Created);
        Assert.EndsWith($"/api/shipments/{shipment.Id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ShipmentStatus.InTransit, shipment.Status);
        Assert.Equal(order.Id, shipment.TransportOrderId);
        Assert.Equal(vehicle.Id, shipment.VehicleId);
        Assert.Equal(TrackingEventType.ShipmentStarted, shipment.LastEventType);

        await using var db = factory.CreateDbContext();
        var stored = await db.Shipments.AsNoTracking().Include(s => s.TrackingEvents).SingleAsync(s => s.Id == shipment.Id);
        Assert.Equal(ShipmentStatus.InTransit, stored.Status);
        Assert.Null(stored.DeliveredAt);
        var started = Assert.Single(stored.TrackingEvents);
        Assert.Equal(TrackingEventType.ShipmentStarted, started.EventType);
        Assert.Equal("Wrocław", started.Location);
        Assert.Equal(TransportOrderStatus.InTransit, (await db.TransportOrders.SingleAsync(o => o.Id == order.Id)).Status);
        Assert.Equal(VehicleStatus.InTransit, (await db.Vehicles.SingleAsync(v => v.Id == vehicle.Id)).Status);
        Assert.Equal(ReservationStatus.Active, (await db.VehicleReservations.SingleAsync(r => r.TransportOrderId == order.Id)).Status);
    }

    [Fact]
    public async Task AddTrackingEvent_PersistsEvent_AndListsChronologically()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var order = await _api.CreateApprovedOrderAsync(Pickup, Delivery);
        await _api.AssignAsync(order.Id, vehicle.Id);
        var shipment = await _api.StartShipmentAsync(order.Id);
        var timestamp = DateTime.UtcNow.AddMinutes(30);

        var trackingEvent = await _api.AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.LocationUpdated,
            Location = "  Oleśnica  ",
            Description = "Passing the S8 junction",
            Timestamp = timestamp,
        });

        Assert.Equal(TrackingEventType.LocationUpdated, trackingEvent.EventType);
        Assert.Equal("Oleśnica", trackingEvent.Location);

        await using var db = factory.CreateDbContext();
        var stored = await db.TrackingEvents.AsNoTracking().SingleAsync(e => e.Id == trackingEvent.Id);
        Assert.Equal(shipment.Id, stored.ShipmentId);
        Assert.Equal("Oleśnica", stored.Location);
        Assert.Equal("Passing the S8 junction", stored.Description);
        Assert.Equal(timestamp, stored.Timestamp, TimeSpan.FromMilliseconds(1));

        var events = await _api.GetAsync<List<TrackingEventDto>>($"/api/shipments/{shipment.Id}/events");
        Assert.Equal([TrackingEventType.ShipmentStarted, TrackingEventType.LocationUpdated], events.Select(e => e.EventType));
        var refreshed = await _api.GetAsync<ShipmentDto>($"/api/shipments/{shipment.Id}");
        Assert.Equal(TrackingEventType.LocationUpdated, refreshed.LastEventType);
    }

    [Fact]
    public async Task Deliver_CompletesShipmentReservationAndReleasesVehicle()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var order = await _api.CreateApprovedOrderAsync(Pickup, Delivery);
        await _api.AssignAsync(order.Id, vehicle.Id);
        var shipment = await _api.StartShipmentAsync(order.Id);

        var delivered = await _api.DeliverAsync(shipment.Id, new DeliverShipmentRequest { Location = "Poznań, gate 4" });

        Assert.Equal(ShipmentStatus.Delivered, delivered.Status);
        Assert.NotNull(delivered.DeliveredAt);
        Assert.Equal(TrackingEventType.ShipmentDelivered, delivered.LastEventType);

        await using var db = factory.CreateDbContext();
        var stored = await db.Shipments.AsNoTracking().Include(s => s.TrackingEvents).SingleAsync(s => s.Id == shipment.Id);
        Assert.Equal(ShipmentStatus.Delivered, stored.Status);
        Assert.NotNull(stored.DeliveredAt);
        Assert.Contains(stored.TrackingEvents, e => e.EventType == TrackingEventType.ShipmentDelivered && e.Location == "Poznań, gate 4");
        Assert.Equal(TransportOrderStatus.Delivered, (await db.TransportOrders.SingleAsync(o => o.Id == order.Id)).Status);
        Assert.Equal(ReservationStatus.Completed, (await db.VehicleReservations.SingleAsync(r => r.TransportOrderId == order.Id)).Status);
        Assert.Equal(VehicleStatus.Available, (await db.Vehicles.SingleAsync(v => v.Id == vehicle.Id)).Status);
    }

    [Fact]
    public async Task Deliver_VehicleWithAnotherActiveReservation_BecomesReserved()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var order = await _api.CreateApprovedOrderAsync(Pickup, Delivery);
        var nextOrder = await _api.CreateApprovedOrderAsync(Delivery.AddDays(2), Delivery.AddDays(3));
        await _api.AssignAsync(order.Id, vehicle.Id);
        await _api.AssignAsync(nextOrder.Id, vehicle.Id);
        var shipment = await _api.StartShipmentAsync(order.Id);

        await _api.DeliverAsync(shipment.Id);

        await using var db = factory.CreateDbContext();
        Assert.Equal(VehicleStatus.Reserved, (await db.Vehicles.SingleAsync(v => v.Id == vehicle.Id)).Status);
        Assert.Equal(ReservationStatus.Active, (await db.VehicleReservations.SingleAsync(r => r.TransportOrderId == nextOrder.Id)).Status);
    }

    [Fact]
    public async Task CreateSettlement_WithExplicitRateAndCharges_StoresRoundedCosts()
    {
        var (order, _, _) = await _api.CreateDeliveredOrderAsync(distanceKm: 123.45m);

        var response = await _api.SettleRawAsync(order.Id, new CreateSettlementRequest
        {
            RatePerKm = 3.333m,
            AdditionalCharges =
            [
                new CreateAdditionalChargeRequest { Description = "Motorway tolls", Amount = 99.995m },
                new CreateAdditionalChargeRequest { Description = "Waiting time", Amount = 50.5m },
            ],
        });

        var settlement = await TmsApiClient.ReadAsync<SettlementDto>(response, HttpStatusCode.Created);
        Assert.EndsWith($"/api/settlements/{settlement.Id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        // 123.45 km × 3.333 PLN/km = 411.45885 → 411.46; 99.995 → 100.00 (midpoint away from zero) + 50.50.
        Assert.Equal(123.45m, settlement.DistanceKm);
        Assert.Equal(3.333m, settlement.RatePerKm);
        Assert.Equal(411.46m, settlement.BaseCost);
        Assert.Equal(150.50m, settlement.AdditionalChargesTotal);
        Assert.Equal(561.96m, settlement.TotalCost);
        Assert.Equal("PLN", settlement.Currency);
        Assert.Equal(2, settlement.AdditionalCharges.Count);

        await using var db = factory.CreateDbContext();
        var stored = await db.Settlements.AsNoTracking().Include(s => s.AdditionalCharges).SingleAsync(s => s.TransportOrderId == order.Id);
        Assert.Equal(411.46m, stored.BaseCost);
        Assert.Equal(150.50m, stored.AdditionalChargesTotal);
        Assert.Equal(561.96m, stored.TotalCost);
        Assert.Equal("PLN", stored.Currency);
        Assert.Equal([50.50m, 100.00m], stored.AdditionalCharges.Select(c => c.Amount).Order());

        var reloaded = await _api.GetAsync<TransportOrderDto>($"/api/transport-orders/{order.Id}");
        Assert.Equal(settlement.Id, reloaded.SettlementId);
        Assert.Equal(TransportOrderStatus.Settled, reloaded.Status);
    }

    [Fact]
    public async Task CreateSettlement_OrderAlreadySettled_Returns409AndKeepsExistingSettlement()
    {
        var (order, _, _) = await _api.CreateDeliveredOrderAsync(distanceKm: 100m);
        var first = await _api.SettleAsync(order.Id, new CreateSettlementRequest { RatePerKm = 4m });

        var response = await _api.SettleRawAsync(order.Id, new CreateSettlementRequest { RatePerKm = 9m });

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict, BusinessRuleIds.SingleSettlement);
        await using var db = factory.CreateDbContext();
        var stored = Assert.Single(await db.Settlements.AsNoTracking().Where(s => s.TransportOrderId == order.Id).ToListAsync());
        Assert.Equal(first.Id, stored.Id);
        Assert.Equal(400m, stored.TotalCost);
        Assert.Equal(TransportOrderStatus.Settled, (await db.TransportOrders.AsNoTracking().SingleAsync(o => o.Id == order.Id)).Status);
    }

    [Fact]
    public async Task CreateSettlement_WithoutRate_UsesFreightRateOfVehicleType()
    {
        var (order, _, _) = await _api.CreateDeliveredOrderAsync(distanceKm: 250m, vehicleType: VehicleType.HeavyTruck);

        var settlement = await _api.SettleAsync(order.Id);

        // Seeded freight rate HeavyTruck = 5.60 PLN/km.
        Assert.Equal(5.60m, settlement.RatePerKm);
        Assert.Equal(1400.00m, settlement.BaseCost);
        Assert.Equal(0m, settlement.AdditionalChargesTotal);
        Assert.Equal(1400.00m, settlement.TotalCost);
        Assert.Empty(settlement.AdditionalCharges);
    }

    [Fact]
    public async Task Cancel_AssignedOrder_ReleasesReservationAndVehicle()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var order = await _api.CreateApprovedOrderAsync(Pickup, Delivery);
        await _api.AssignAsync(order.Id, vehicle.Id);

        var response = await _api.PostAsync($"/api/transport-orders/{order.Id}/cancel", new CancelTransportOrderRequest { Reason = "Customer withdrew" });

        var cancelled = await TmsApiClient.ReadAsync<TransportOrderDto>(response, HttpStatusCode.OK);
        Assert.Equal(TransportOrderStatus.Cancelled, cancelled.Status);
        await using var db = factory.CreateDbContext();
        var reservation = await db.VehicleReservations.AsNoTracking().SingleAsync(r => r.TransportOrderId == order.Id);
        Assert.Equal(ReservationStatus.Released, reservation.Status);
        Assert.NotNull(reservation.ReleasedAt);
        Assert.Equal(VehicleStatus.Available, (await db.Vehicles.SingleAsync(v => v.Id == vehicle.Id)).Status);
        Assert.Equal("Customer withdrew", (await db.TransportOrders.SingleAsync(o => o.Id == order.Id)).CancellationReason);

        // The released period can be reserved again.
        var replacement = await _api.CreateApprovedOrderAsync(Pickup, Delivery);
        await _api.AssignAsync(replacement.Id, vehicle.Id);
    }
}
