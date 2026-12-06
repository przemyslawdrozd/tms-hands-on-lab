using System.Net;
using Microsoft.EntityFrameworkCore;
using Tms.Core;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.IntegrationTests.Infrastructure;

namespace Tms.IntegrationTests;

public sealed class TransportDelayAlertTests(SeededTmsApiFactory factory) : IClassFixture<SeededTmsApiFactory>
{
    private readonly TmsApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task PostDelayEvent_NewEvent_Returns201AndPersistsLinkedAlert()
    {
        var (orderId, shipment) = await CreateInTransitShipmentAsync();
        var timestamp = TmsApiClient.PlanningBase.AddHours(3);

        var response = await _api.PostAsync($"/api/shipments/{shipment.Id}/events", new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "  Poznań  ",
            Description = "  Traffic congestion  ",
            Timestamp = timestamp,
        });

        var trackingEvent = await TmsApiClient.ReadAsync<TrackingEventDto>(response, HttpStatusCode.Created);
        Assert.Equal("Poznań", trackingEvent.Location);
        Assert.Equal("Traffic congestion", trackingEvent.Description);
        Assert.Equal(timestamp, trackingEvent.Timestamp);

        await using var db = factory.CreateDbContext();
        var storedEvent = await db.TrackingEvents.AsNoTracking().SingleAsync(e => e.Id == trackingEvent.Id);
        var alert = await db.DelayAlerts.AsNoTracking().SingleAsync(a => a.TransportOrderId == orderId);
        Assert.Equal(shipment.Id, storedEvent.ShipmentId);
        Assert.Equal(TrackingEventType.ShipmentDelayed, storedEvent.EventType);
        Assert.Equal(orderId, alert.TransportOrderId);
        Assert.Equal(shipment.Id, alert.ShipmentId);
        Assert.Equal(storedEvent.Id, alert.SourceEventId);
        Assert.Equal("Traffic congestion", alert.Description);
        Assert.Equal(timestamp, alert.Date);
        Assert.Equal(DelayAlertStatus.Open, alert.Status);
    }

    [Fact]
    public async Task PostDelayEvent_IdenticalReplay_Returns200WithoutDuplicateAlert()
    {
        var (_, shipment) = await CreateInTransitShipmentAsync();
        var request = new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Description = "Traffic congestion",
            Timestamp = TmsApiClient.PlanningBase.AddHours(3),
        };
        var firstResponse = await _api.PostAsync($"/api/shipments/{shipment.Id}/events", request);
        var first = await TmsApiClient.ReadAsync<TrackingEventDto>(firstResponse, HttpStatusCode.Created);

        var replayResponse = await _api.PostAsync($"/api/shipments/{shipment.Id}/events", request);

        var replay = await TmsApiClient.ReadAsync<TrackingEventDto>(replayResponse, HttpStatusCode.OK);
        Assert.Equal(first.Id, replay.Id);
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.TrackingEvents.CountAsync(
            e => e.ShipmentId == shipment.Id && e.EventType == TrackingEventType.ShipmentDelayed));
        Assert.Single(await db.DelayAlerts.Where(a => a.ShipmentId == shipment.Id).ToListAsync());
    }

    [Fact]
    public async Task PostDelayEvent_AnotherDelayWhileOpen_PersistsEventAndKeepsOriginalAlert()
    {
        var (orderId, shipment) = await CreateInTransitShipmentAsync();
        var originalRequest = new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Description = "Traffic congestion",
            Timestamp = TmsApiClient.PlanningBase.AddHours(3),
        };
        var originalResponse = await _api.PostAsync($"/api/shipments/{shipment.Id}/events", originalRequest);
        var original = await TmsApiClient.ReadAsync<TrackingEventDto>(originalResponse, HttpStatusCode.Created);

        var nextResponse = await _api.PostAsync($"/api/shipments/{shipment.Id}/events", new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Stryków",
            Description = "Road closure",
            Timestamp = TmsApiClient.PlanningBase.AddHours(4),
        });

        var second = await TmsApiClient.ReadAsync<TrackingEventDto>(nextResponse, HttpStatusCode.Created);
        Assert.NotEqual(original.Id, second.Id);
        await using var db = factory.CreateDbContext();
        Assert.Equal(2, await db.TrackingEvents.CountAsync(
            e => e.ShipmentId == shipment.Id && e.EventType == TrackingEventType.ShipmentDelayed));
        var alert = await db.DelayAlerts.AsNoTracking().SingleAsync(a => a.TransportOrderId == orderId);
        Assert.Equal(original.Id, alert.SourceEventId);
        Assert.Equal("Traffic congestion", alert.Description);
    }

    [Fact]
    public async Task DeliverShipment_OpenAlert_ResolvesAlert()
    {
        var (orderId, shipment) = await CreateInTransitShipmentAsync();
        var delayResponse = await _api.PostAsync($"/api/shipments/{shipment.Id}/events", new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Description = "Traffic congestion",
            Timestamp = TmsApiClient.PlanningBase.AddHours(3),
        });
        await TmsApiClient.ReadAsync<TrackingEventDto>(delayResponse, HttpStatusCode.Created);

        var delivered = await _api.DeliverAsync(shipment.Id);

        Assert.Equal(ShipmentStatus.Delivered, delivered.Status);
        await using var db = factory.CreateDbContext();
        var alert = await db.DelayAlerts.AsNoTracking().SingleAsync(a => a.TransportOrderId == orderId);
        Assert.Equal(DelayAlertStatus.Resolved, alert.Status);
        Assert.Empty(await db.DelayAlerts.AsNoTracking()
            .Where(a => a.ShipmentId == shipment.Id && a.Status == DelayAlertStatus.Open)
            .ToListAsync());
        Assert.Equal(TransportOrderStatus.Delivered, (await db.TransportOrders
            .AsNoTracking()
            .SingleAsync(o => o.Id == orderId)).Status);
    }

    [Fact]
    public async Task PostDelayEvent_MissingTimestamp_Returns400()
    {
        var (_, shipment) = await CreateInTransitShipmentAsync();

        var response = await _api.PostAsync($"/api/shipments/{shipment.Id}/events", new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
        });

        await ProblemAssert.HasValidationProblemAsync(response, ruleId: null, "timestamp");
        await using var db = factory.CreateDbContext();
        Assert.False(await db.TrackingEvents.AnyAsync(e => e.ShipmentId == shipment.Id && e.EventType == TrackingEventType.ShipmentDelayed));
        Assert.False(await db.DelayAlerts.AnyAsync(a => a.ShipmentId == shipment.Id));
    }

    [Fact]
    public async Task PostEvent_UnknownShipment_Returns404()
    {
        var response = await _api.PostAsync("/api/shipments/999999/events", new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Timestamp = TmsApiClient.PlanningBase,
        });

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.NotFound, ruleId: null);
    }

    [Fact]
    public async Task PostEvent_ShipmentNotInTransit_Returns409Lifecycle()
    {
        var response = await _api.PostAsync("/api/shipments/1/events", new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Timestamp = TmsApiClient.PlanningBase,
        });

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict, BusinessRuleIds.Lifecycle);
    }

    private async Task<(int OrderId, ShipmentDto Shipment)> CreateInTransitShipmentAsync()
    {
        var vehicle = await _api.CreateVehicleAsync();
        var order = await _api.CreateApprovedOrderAsync(
            TmsApiClient.PlanningBase,
            TmsApiClient.PlanningBase.AddDays(1));
        await _api.AssignAsync(order.Id, vehicle.Id);
        return (order.Id, await _api.StartShipmentAsync(order.Id));
    }
}
