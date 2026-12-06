using Microsoft.EntityFrameworkCore;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.IntegrationTests.Infrastructure;

namespace Tms.IntegrationTests;

/// <summary>
/// The complete business scenario in one test, as a user of the UI would perform it.
/// Database: <b>seeded</b> and owned exclusively by this class, so dashboard deltas are deterministic.
/// </summary>
public sealed class EndToEndScenarioTests(SeededTmsApiFactory factory) : IClassFixture<SeededTmsApiFactory>
{
    private readonly TmsApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task FullScenario_CreateApproveAssignStartTrackDeliverSettle_UpdatesStatusesAndDashboard()
    {
        var pickup = new DateTime(2027, 4, 6, 6, 0, 0, DateTimeKind.Utc);
        var delivery = new DateTime(2027, 4, 7, 14, 0, 0, DateTimeKind.Utc);
        var initialDashboard = await _api.GetDashboardAsync();

        // A new in-service vehicle joins the fleet (LightTruck → seeded freight rate 4.10 PLN/km).
        var vehicle = await _api.CreateVehicleAsync(VehicleType.LightTruck, maxCapacityKg: 6500m);

        // 1. Create (Draft) and approve.
        var order = await _api.CreateOrderAsync(TmsApiClient.OrderRequest(pickup, delivery, cargoWeightKg: 6200m, distanceKm: 412.5m));
        Assert.Equal(TransportOrderStatus.Draft, order.Status);
        Assert.Equal(TransportOrderStatus.Approved, (await _api.ApproveAsync(order.Id)).Status);

        var afterApproval = await _api.GetDashboardAsync();
        Assert.Equal(initialDashboard.TotalTransportOrders + 1, afterApproval.TotalTransportOrders);
        Assert.Equal(initialDashboard.ApprovedOrders + 1, afterApproval.ApprovedOrders);
        Assert.Equal(initialDashboard.AvailableVehicles + 1, afterApproval.AvailableVehicles);
        Assert.Equal(order.Id, afterApproval.RecentTransportOrders[0].Id);

        // 2. Available vehicles for the order: only in-service vehicles with enough capacity and a free period.
        var available = await _api.GetAsync<List<VehicleDto>>($"/api/vehicles/available?transportOrderId={order.Id}");
        Assert.Contains(available, v => v.Id == vehicle.Id);
        Assert.All(available, v => Assert.True(v.MaxCapacityKg >= 6200m));
        Assert.DoesNotContain(available, v => v.Status is VehicleStatus.Maintenance or VehicleStatus.OutOfService);

        // 3. Assign.
        var assigned = await _api.AssignAsync(order.Id, vehicle.Id);
        Assert.Equal(TransportOrderStatus.Assigned, assigned.Status);
        Assert.Equal(VehicleStatus.Reserved, (await _api.GetAsync<VehicleDto>($"/api/vehicles/{vehicle.Id}")).Status);
        var stillAvailable = await _api.GetAsync<List<VehicleDto>>(
            $"/api/vehicles/available?from={pickup:O}&to={delivery:O}&minCapacityKg=6200");
        Assert.DoesNotContain(stillAvailable, v => v.Id == vehicle.Id);

        // 4. Start the shipment.
        var shipment = await _api.StartShipmentAsync(order.Id);
        var inTransit = await _api.GetDashboardAsync();
        Assert.Equal(initialDashboard.ActiveShipments + 1, inTransit.ActiveShipments);
        Assert.Equal(initialDashboard.AvailableVehicles, inTransit.AvailableVehicles);

        // 5. Tracking events.
        await _api.AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.VehicleDeparted,
            Location = "Wrocław",
            Description = "Left the depot",
        });
        await _api.AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Września",
            Description = "Traffic jam on the A2",
            Timestamp = DateTime.UtcNow,
        });

        // 6. Deliver.
        var delivered = await _api.DeliverAsync(shipment.Id);
        Assert.Equal(ShipmentStatus.Delivered, delivered.Status);
        var events = await _api.GetAsync<List<TrackingEventDto>>($"/api/shipments/{shipment.Id}/events");
        Assert.Equal(
            [TrackingEventType.ShipmentStarted, TrackingEventType.VehicleDeparted, TrackingEventType.ShipmentDelayed, TrackingEventType.ShipmentDelivered],
            events.Select(e => e.EventType));

        // 7. Settle with the default freight rate and one additional charge.
        var settlement = await _api.SettleAsync(order.Id, new CreateSettlementRequest
        {
            AdditionalCharges = [new CreateAdditionalChargeRequest { Description = "Unloading assistance", Amount = 75.25m }],
        });
        // 412.5 km × 4.10 PLN/km = 1691.25; + 75.25 = 1766.50 PLN.
        Assert.Equal(4.10m, settlement.RatePerKm);
        Assert.Equal(1691.25m, settlement.BaseCost);
        Assert.Equal(1766.50m, settlement.TotalCost);

        // 8. Final state through the API...
        var final = await _api.GetAsync<TransportOrderDto>($"/api/transport-orders/{order.Id}");
        Assert.Equal(TransportOrderStatus.Settled, final.Status);
        Assert.Equal(shipment.Id, final.ShipmentId);
        Assert.Equal(settlement.Id, final.SettlementId);
        Assert.Equal(vehicle.Id, final.AssignedVehicleId);
        Assert.Contains(await _api.GetAsync<List<SettlementDto>>("/api/settlements"), s => s.Id == settlement.Id);
        Assert.Equal(VehicleStatus.Available, (await _api.GetAsync<VehicleDto>($"/api/vehicles/{vehicle.Id}")).Status);

        var finalDashboard = await _api.GetDashboardAsync();
        Assert.Equal(initialDashboard.TotalTransportOrders + 1, finalDashboard.TotalTransportOrders);
        Assert.Equal(initialDashboard.DraftOrders, finalDashboard.DraftOrders);
        Assert.Equal(initialDashboard.ApprovedOrders, finalDashboard.ApprovedOrders);
        Assert.Equal(initialDashboard.ActiveShipments, finalDashboard.ActiveShipments);
        Assert.Equal(initialDashboard.DeliveredShipments + 1, finalDashboard.DeliveredShipments);
        Assert.Equal(initialDashboard.AvailableVehicles + 1, finalDashboard.AvailableVehicles);
        Assert.Equal(initialDashboard.TotalTransportCosts + 1766.50m, finalDashboard.TotalTransportCosts);
        Assert.Equal("PLN", finalDashboard.Currency);
        Assert.Equal(TransportOrderStatus.Settled, finalDashboard.RecentTransportOrders[0].Status);

        // ...and in the database.
        await using var db = factory.CreateDbContext();
        var storedOrder = await db.TransportOrders.AsNoTracking()
            .Include(o => o.Shipment).Include(o => o.Settlement).Include(o => o.Reservations)
            .SingleAsync(o => o.Id == order.Id);
        Assert.Equal(TransportOrderStatus.Settled, storedOrder.Status);
        Assert.Equal(ShipmentStatus.Delivered, storedOrder.Shipment!.Status);
        Assert.Equal(1766.50m, storedOrder.Settlement!.TotalCost);
        Assert.Equal(ReservationStatus.Completed, Assert.Single(storedOrder.Reservations).Status);
        Assert.Equal(4, await db.TrackingEvents.CountAsync(e => e.ShipmentId == shipment.Id));
    }
}
