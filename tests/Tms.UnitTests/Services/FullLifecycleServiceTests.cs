using Microsoft.EntityFrameworkCore;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.UnitTests.TestSupport;

namespace Tms.UnitTests.Services;

/// <summary>End-to-end happy path through all services: Draft → Approved → Assigned → InTransit → Delivered → Settled.</summary>
public class FullLifecycleServiceTests : ServiceTestBase
{
    [Fact]
    public async Task FullLifecycle_FromDraftToSettled()
    {
        var vehicle = TestData.Vehicle();
        await Db.SeedAsync(vehicle);

        var created = await OrderService().CreateAsync(TestData.OrderRequest());
        Assert.Equal(TransportOrderStatus.Draft, created.Status);

        Assert.Equal(TransportOrderStatus.Approved, (await OrderService().ApproveAsync(created.Id)).Status);
        Assert.Equal(TransportOrderStatus.Assigned, (await AssignAsync(created.Id, vehicle.Id)).Status);

        var shipment = await ShipmentService().StartShipmentAsync(created.Id);
        await ShipmentService().AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.LocationUpdated,
            Location = "Toruń",
        });
        await ShipmentService().DeliverAsync(shipment.Id, null);

        var settlement = await SettlementService().CreateAsync(created.Id, new CreateSettlementRequest { RatePerKm = 4m });
        Assert.Equal(1400m, settlement.TotalCost);

        await using var q = Query();
        var order = await q.TransportOrders.SingleAsync();
        Assert.Equal(TransportOrderStatus.Settled, order.Status);
        Assert.Equal(ReservationStatus.Completed, (await q.VehicleReservations.SingleAsync()).Status);
        Assert.Equal(VehicleStatus.Available, (await q.Vehicles.SingleAsync()).Status);
        Assert.Equal(
            [TrackingEventType.ShipmentStarted, TrackingEventType.LocationUpdated, TrackingEventType.ShipmentDelivered],
            await q.TrackingEvents.OrderBy(e => e.Id).Select(e => e.EventType).ToListAsync());
    }
}
