using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Exceptions;
using Tms.UnitTests.TestSupport;

namespace Tms.UnitTests.Services;

public class ShipmentServiceTests : ServiceTestBase
{
    [Fact]
    [Trait("Rule", "START_ONLY_ASSIGNED")]
    public async Task StartShipment_AssignedOrder_CreatesShipmentAndStartedEvent()
    {
        var (orderId, vehicleId) = await AssignedOrderAsync();
        Clock.Advance(TimeSpan.FromHours(2));

        var dto = await ShipmentService().StartShipmentAsync(orderId);

        Assert.Equal(ShipmentStatus.InTransit, dto.Status);
        Assert.Equal(Now, dto.StartedAt);
        Assert.Equal(TrackingEventType.ShipmentStarted, dto.LastEventType);

        await using var q = Query();
        var shipment = await q.Shipments.Include(s => s.TrackingEvents).SingleAsync();
        Assert.Equal(orderId, shipment.TransportOrderId);
        Assert.Equal(vehicleId, shipment.VehicleId);
        var started = Assert.Single(shipment.TrackingEvents);
        Assert.Equal(TrackingEventType.ShipmentStarted, started.EventType);
        Assert.Equal("Warszawa", started.Location);
        Assert.Equal(Now, started.Timestamp);
        Assert.Equal(TransportOrderStatus.InTransit, (await q.TransportOrders.SingleAsync()).Status);
        Assert.Equal(VehicleStatus.InTransit, (await q.Vehicles.SingleAsync()).Status);
    }

    [Theory]
    [Trait("Rule", "START_ONLY_ASSIGNED")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Approved)]
    [InlineData(TransportOrderStatus.Delivered)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public async Task StartShipment_OrderNotAssigned_Throws(TransportOrderStatus status)
    {
        var order = TestData.Order(status);
        await Db.SeedAsync(order);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            ShipmentService().StartShipmentAsync(order.Id));

        Assert.Equal(BusinessRuleIds.StartOnlyAssigned, ex.RuleId);
        await using var q = Query();
        Assert.Empty(await q.Shipments.ToListAsync());
    }

    [Fact]
    [Trait("Rule", "START_ONLY_ASSIGNED")]
    public async Task StartShipment_AssignedOrderWithoutVehicle_Throws()
    {
        var order = TestData.Order(TransportOrderStatus.Assigned);
        await Db.SeedAsync(order);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            ShipmentService().StartShipmentAsync(order.Id));

        Assert.Equal(BusinessRuleIds.StartOnlyAssigned, ex.RuleId);
    }

    [Fact]
    [Trait("Rule", "START_ONLY_ASSIGNED")]
    public async Task StartShipment_Twice_Throws()
    {
        var (orderId, _) = await AssignedOrderAsync();
        await ShipmentService().StartShipmentAsync(orderId);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            ShipmentService().StartShipmentAsync(orderId));

        Assert.Equal(BusinessRuleIds.StartOnlyAssigned, ex.RuleId);
        await using var q = Query();
        Assert.Equal(1, await q.Shipments.CountAsync());
    }

    [Theory]
    [Trait("Rule", "VEHICLE_NOT_IN_SERVICE")]
    [InlineData(VehicleStatus.Maintenance)]
    [InlineData(VehicleStatus.OutOfService)]
    public async Task StartShipment_VehicleNotInService_Throws(VehicleStatus status)
    {
        // The vehicle broke down after assignment (status forced directly; the API forbids this transition).
        var (orderId, vehicleId) = await AssignedOrderAsync();
        await using (var ctx = Db.CreateContext())
        {
            await ctx.Vehicles.Where(v => v.Id == vehicleId)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, status));
        }

        var ex = await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            ShipmentService().StartShipmentAsync(orderId));

        Assert.Equal(BusinessRuleIds.VehicleNotInService, ex.RuleId);
        await using var q = Query();
        Assert.Empty(await q.Shipments.ToListAsync());
        Assert.Equal(TransportOrderStatus.Assigned, (await q.TransportOrders.SingleAsync()).Status);
    }

    [Fact]
    public async Task Deliver_InTransitShipment_CompletesReservationAndFreesVehicle()
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);
        Clock.Advance(TimeSpan.FromDays(1));

        var dto = await ShipmentService().DeliverAsync(shipment.Id, new DeliverShipmentRequest { Location = " Gdańsk port " });

        Assert.Equal(ShipmentStatus.Delivered, dto.Status);
        Assert.Equal(Now, dto.DeliveredAt);
        await using var q = Query();
        Assert.Equal(TransportOrderStatus.Delivered, (await q.TransportOrders.SingleAsync()).Status);
        Assert.Equal(ReservationStatus.Completed, (await q.VehicleReservations.SingleAsync()).Status);
        Assert.Equal(VehicleStatus.Available, (await q.Vehicles.SingleAsync()).Status);
        var delivered = await q.TrackingEvents.SingleAsync(e => e.EventType == TrackingEventType.ShipmentDelivered);
        Assert.Equal("Gdańsk port", delivered.Location);
    }

    [Fact]
    public async Task Deliver_VehicleWithAnotherActiveReservation_StaysReserved()
    {
        var vehicle = TestData.Vehicle();
        var first = TestData.Order();
        var later = TestData.Order(pickup: TestData.Delivery, delivery: TestData.Delivery.AddDays(1));
        await Db.SeedAsync(vehicle, first, later);
        await AssignAsync(first.Id, vehicle.Id);
        await AssignAsync(later.Id, vehicle.Id);
        var shipment = await ShipmentService().StartShipmentAsync(first.Id);

        await ShipmentService().DeliverAsync(shipment.Id, null);

        await using var q = Query();
        Assert.Equal(VehicleStatus.Reserved, (await q.Vehicles.SingleAsync()).Status);
    }

    [Fact]
    public async Task Deliver_AlreadyDelivered_ThrowsInvalidTransition()
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);
        await ShipmentService().DeliverAsync(shipment.Id, null);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            ShipmentService().DeliverAsync(shipment.Id, null));

        Assert.Equal(BusinessRuleIds.Lifecycle, ex.RuleId);
    }

    [Fact]
    public async Task AddEvent_SystemEventType_IsRejected()
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => ShipmentService().AddEventAsync(
            shipment.Id,
            new AddTrackingEventRequest { EventType = TrackingEventType.ShipmentDelivered, Location = "Toruń" }));

        Assert.Contains("eventType", ex.Errors.Keys);
    }

    private async Task<(int OrderId, int VehicleId)> AssignedOrderAsync()
    {
        var vehicle = TestData.Vehicle();
        var order = TestData.Order();
        await Db.SeedAsync(vehicle, order);
        await AssignAsync(order.Id, vehicle.Id);
        return (order.Id, vehicle.Id);
    }
}
