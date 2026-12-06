using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.IntegrationTests.Infrastructure;

namespace Tms.IntegrationTests;

public sealed class ActiveAlertsTests(EmptyTmsApiFactory factory) : IClassFixture<EmptyTmsApiFactory>
{
    private readonly TmsApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task GetActiveAlerts_OpenAndResolved_ReturnsOpenNewestFirstAndEmptyWhenNone()
    {
        var empty = await TmsApiClient.ReadAsync<DelayAlertDto[]>(
            await _api.GetAsync("/api/alerts?status=active"), HttpStatusCode.OK);
        Assert.Empty(empty);

        var older = await CreateAlertAsync("Older delay", TmsApiClient.PlanningBase.AddHours(1));
        var newer = await CreateAlertAsync("Newer delay", TmsApiClient.PlanningBase.AddHours(3));
        var resolved = await CreateAlertAsync("Resolved delay", TmsApiClient.PlanningBase.AddHours(4));
        await using (var db = factory.CreateDbContext())
        {
            var stored = await db.DelayAlerts.SingleAsync(a => a.SourceEventId == resolved.Event.Id);
            stored.Status = DelayAlertStatus.Resolved;
            await db.SaveChangesAsync();
        }

        var alerts = await TmsApiClient.ReadAsync<DelayAlertDto[]>(
            await _api.GetAsync("/api/alerts?status=active"), HttpStatusCode.OK);
        Assert.Equal(2, alerts.Length);
        Assert.Equal(newer.Event.Id, alerts[0].SourceEventId);
        Assert.Equal(older.Event.Id, alerts[1].SourceEventId);
        Assert.Equal(newer.OrderId, alerts[0].TransportOrderId);
        Assert.Equal(newer.Shipment.Id, alerts[0].ShipmentId);
        Assert.Equal("Newer delay", alerts[0].Description);
        Assert.Equal(newer.Event.Timestamp, alerts[0].Date);
        Assert.Equal(DelayAlertStatus.Open, alerts[0].Status);
        Assert.True(alerts[0].Id > 0);

        using var json = JsonDocument.Parse(await (await _api.GetAsync("/api/alerts?status=active")).Content.ReadAsStringAsync());
        Assert.Equal("Open", json.RootElement[0].GetProperty("status").GetString());

        await ProblemAssert.HasValidationProblemAsync(
            await _api.GetAsync("/api/alerts?status=resolved"), ruleId: null, "status");
    }

    private async Task<(int OrderId, ShipmentDto Shipment, TrackingEventDto Event)> CreateAlertAsync(
        string description, DateTime timestamp)
    {
        var vehicle = await _api.CreateVehicleAsync();
        var order = await _api.CreateApprovedOrderAsync(
            TmsApiClient.PlanningBase, TmsApiClient.PlanningBase.AddDays(1));
        await _api.AssignAsync(order.Id, vehicle.Id);
        var shipment = await _api.StartShipmentAsync(order.Id);
        var trackingEvent = await _api.AddEventAsync(shipment.Id, new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelayed,
            Location = "Poznań",
            Description = description,
            Timestamp = timestamp,
        });
        return (order.Id, shipment, trackingEvent);
    }
}
