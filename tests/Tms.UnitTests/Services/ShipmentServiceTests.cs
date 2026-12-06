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
    [Trait("Rule", "BR-004")]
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
    [Trait("Rule", "BR-004")]
    [InlineData(TransportOrderStatus.Draft)]
    [InlineData(TransportOrderStatus.Approved)]
    [InlineData(TransportOrderStatus.Delivered)]
    [InlineData(TransportOrderStatus.Cancelled)]
    public async Task StartShipment_OrderNotAssigned_ThrowsBR004(TransportOrderStatus status)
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
    [Trait("Rule", "BR-004")]
    public async Task StartShipment_AssignedOrderWithoutVehicle_ThrowsBR004()
    {
        var order = TestData.Order(TransportOrderStatus.Assigned);
        await Db.SeedAsync(order);

        var ex = await Assert.ThrowsAsync<InvalidStatusTransitionException>(() =>
            ShipmentService().StartShipmentAsync(order.Id));

        Assert.Equal(BusinessRuleIds.StartOnlyAssigned, ex.RuleId);
    }

    [Fact]
    [Trait("Rule", "BR-004")]
    public async Task StartShipment_Twice_ThrowsBR004()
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
    [Trait("Rule", "BR-010")]
    [InlineData(VehicleStatus.Maintenance)]
    [InlineData(VehicleStatus.OutOfService)]
    public async Task StartShipment_VehicleNotInService_ThrowsBR010(VehicleStatus status)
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
    [Trait("Rule", "BR-011")]
    public async Task MarkDelivered_OpenAlert_ResolvesAlert()
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);
        await ShipmentService().AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Description = "Traffic congestion",
            Timestamp = Now.AddMinutes(15),
        });

        Clock.Advance(TimeSpan.FromDays(1));
        var delivered = await ShipmentService().DeliverAsync(shipment.Id, null);

        Assert.Equal(ShipmentStatus.Delivered, delivered.Status);
        await using var q = Query();
        var alert = await q.DelayAlerts.SingleAsync(a => a.TransportOrderId == orderId);
        Assert.Equal(DelayAlertStatus.Resolved, alert.Status);
        Assert.Empty(await q.DelayAlerts
            .Where(a => a.ShipmentId == shipment.Id && a.Status == DelayAlertStatus.Open)
            .ToListAsync());
        Assert.Equal(TransportOrderStatus.Delivered, (await q.TransportOrders.SingleAsync()).Status);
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

    [Fact]
    [Trait("Rule", "BR-011")]
    public async Task AddEvent_ShipmentDelayed_CreatesLinkedOpenAlert()
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);
        var timestamp = DateTime.SpecifyKind(Now.AddMinutes(15), DateTimeKind.Unspecified);
        var request = new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "  Poznań  ",
            Description = "  Traffic congestion  ",
            Timestamp = timestamp,
        };

        var trackingEvent = await ShipmentService().AddEventAsync(shipment.Id, request);

        Assert.Equal(DateTimeKind.Utc, trackingEvent.Timestamp.Kind);
        Assert.Equal(Now.AddMinutes(15), trackingEvent.Timestamp);
        await using var q = Query();
        var storedEvent = await q.TrackingEvents.SingleAsync(e => e.Id == trackingEvent.Id);
        var alert = await q.DelayAlerts.SingleAsync();
        Assert.Equal(TrackingEventType.ShipmentDelayed, storedEvent.EventType);
        Assert.Equal("Poznań", storedEvent.Location);
        Assert.Equal("Traffic congestion", storedEvent.Description);
        Assert.Equal(orderId, alert.TransportOrderId);
        Assert.Equal(shipment.Id, alert.ShipmentId);
        Assert.Equal(storedEvent.Id, alert.SourceEventId);
        Assert.Equal("Traffic congestion", alert.Description);
        Assert.Equal(Now.AddMinutes(15), alert.Date);
        Assert.Equal(DelayAlertStatus.Open, alert.Status);
    }

    [Fact]
    [Trait("Rule", "BR-011")]
    public async Task AddEvent_IdenticalDelayEvent_DoesNotCreateDuplicateAlert()
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);
        var request = new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Description = "Heavy traffic",
            Timestamp = Now.AddMinutes(15),
        };
        var first = await ShipmentService().AddEventAsync(shipment.Id, request);
        var replay = await ShipmentService().AddEventAsync(shipment.Id, request);

        Assert.Equal(first.Id, replay.Id);
        await using var q = Query();
        Assert.Equal(1, await q.TrackingEvents.CountAsync(e => e.EventType == TrackingEventType.ShipmentDelayed));
        Assert.Single(await q.DelayAlerts.ToListAsync());
    }

    [Fact]
    [Trait("Rule", "BR-011")]
    public async Task AddEvent_AnotherDelayWhileOpen_DoesNotCreateSecondAlert()
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);
        var originalEvent = await ShipmentService().AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Description = "Heavy traffic",
            Timestamp = Now.AddMinutes(15),
        });

        var secondEvent = await ShipmentService().AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Stryków",
            Description = "Road closure",
            Timestamp = Now.AddMinutes(30),
        });

        Assert.NotEqual(originalEvent.Id, secondEvent.Id);
        await using var q = Query();
        Assert.Equal(2, await q.TrackingEvents.CountAsync(e => e.EventType == TrackingEventType.ShipmentDelayed));
        var alert = await q.DelayAlerts.SingleAsync();
        Assert.Equal(originalEvent.Id, alert.SourceEventId);
        Assert.Equal("Heavy traffic", alert.Description);
        Assert.Equal(Now.AddMinutes(15), alert.Date);
    }

    [Theory]
    [Trait("Rule", "BR-011")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddEvent_ShipmentDelayed_UsesFallbackForBlankDescription(string? description)
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);

        await ShipmentService().AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Description = description,
            Timestamp = Now.AddMinutes(15),
        });

        await using var q = Query();
        Assert.Equal("Shipment delay reported", (await q.DelayAlerts.SingleAsync()).Description);
    }

    [Fact]
    [Trait("Rule", "BR-011")]
    public async Task AddEvent_ShipmentDelayedWithoutTimestamp_IsRejected()
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);

        var ex = await Assert.ThrowsAsync<RequestValidationException>(() => ShipmentService().AddEventAsync(
            shipment.Id,
            new AddTrackingEventRequest { EventType = TrackingEventType.ShipmentDelayed, Location = "Poznań" }));

        Assert.Contains("timestamp", ex.Errors.Keys);
        await using var q = Query();
        Assert.Empty(await q.DelayAlerts.ToListAsync());
    }

    [Fact]
    [Trait("Rule", "BR-011")]
    public async Task DelayAlerts_UniqueOpenOrderIndex_RejectsSecondOpenAndAllowsResolved()
    {
        var (orderId, _) = await AssignedOrderAsync();
        var shipment = await ShipmentService().StartShipmentAsync(orderId);
        await ShipmentService().AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Description = "Traffic congestion",
            Timestamp = Now.AddMinutes(15),
        });

        int startedEventId;
        await using (var db = Db.CreateContext())
        {
            startedEventId = await db.TrackingEvents
                .Where(e => e.ShipmentId == shipment.Id && e.EventType == TrackingEventType.ShipmentStarted)
                .Select(e => e.Id)
                .SingleAsync();
            db.DelayAlerts.Add(new Tms.Core.Models.DelayAlert
            {
                TransportOrderId = orderId,
                ShipmentId = shipment.Id,
                SourceEventId = startedEventId,
                Description = "duplicate",
                Date = Now,
                Status = DelayAlertStatus.Open,
            });

            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        await using (var db = Db.CreateContext())
        {
            var original = await db.DelayAlerts.SingleAsync(a => a.TransportOrderId == orderId);
            original.Status = DelayAlertStatus.Resolved;
            await db.SaveChangesAsync();

            db.DelayAlerts.Add(new Tms.Core.Models.DelayAlert
            {
                TransportOrderId = orderId,
                ShipmentId = shipment.Id,
                SourceEventId = startedEventId,
                Description = "next alert",
                Date = Now.AddHours(1),
                Status = DelayAlertStatus.Open,
            });
            await db.SaveChangesAsync();
        }

        await using var q = Query();
        Assert.Equal(1, await q.DelayAlerts.CountAsync(a => a.Status == DelayAlertStatus.Open));
        Assert.Equal(1, await q.DelayAlerts.CountAsync(a => a.Status == DelayAlertStatus.Resolved));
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
