using System.Net;
using System.Net.Http.Json;
using Tms.Core;
using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.IntegrationTests.Infrastructure;

namespace Tms.IntegrationTests;

/// <summary>
/// Error handling: RFC 9457 Problem Details (application/problem+json, status, title, instance, traceId, ruleId,
/// errors) for 404, 400 and 409. Database: <b>seeded</b> — the fixed seed ids (plan section 7) provide orders in
/// every status. Requests here are rejected, so the seeded rows are not modified (new rows are created where needed).
/// </summary>
public sealed class ErrorHandlingTests(SeededTmsApiFactory factory) : IClassFixture<SeededTmsApiFactory>
{
    // Seed ids (database/seed-data).
    private const int SettledOrderId = 1;
    private const int DeliveredOrderId = 4;
    private const int InTransitOrderId = 8;
    private const int ApprovedOrderId = 15;
    private const int HeavyApprovedOrderId = 17;
    private const int DraftOrderId = 18;
    private const int SmallVanId = 1;
    private const int AvailableLightTruckId = 3;
    private const int MaintenanceVehicleId = 11;
    private const int DeliveredShipmentId = 1;
    private const int InTransitShipmentId = 6;

    private readonly TmsApiClient _api = new(factory.CreateClient());

    [Theory]
    [InlineData("/api/transport-orders/999999")]
    [InlineData("/api/vehicles/999999")]
    [InlineData("/api/vehicles/999999/reservations")]
    [InlineData("/api/shipments/999999")]
    [InlineData("/api/shipments/999999/events")]
    [InlineData("/api/settlements/999999")]
    [InlineData("/api/vehicles/available?transportOrderId=999999")]
    public async Task Get_UnknownId_Returns404ProblemDetails(string url)
    {
        var response = await _api.GetAsync(url);

        var problem = await ProblemAssert.HasProblemAsync(response, HttpStatusCode.NotFound, ruleId: null);
        Assert.Contains("999999", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Command_OnUnknownOrder_Returns404ProblemDetails()
    {
        await ProblemAssert.HasProblemAsync(await _api.ApproveRawAsync(999999), HttpStatusCode.NotFound, null);
        await ProblemAssert.HasProblemAsync(await _api.AssignRawAsync(ApprovedOrderId, 999999), HttpStatusCode.NotFound, null);
        await ProblemAssert.HasProblemAsync(await _api.StartShipmentRawAsync(999999), HttpStatusCode.NotFound, null);
        await ProblemAssert.HasProblemAsync(await _api.PostAsync("/api/shipments/999999/deliver"), HttpStatusCode.NotFound, null);
    }

    [Fact]
    public async Task CreateOrder_DeliveryNotAfterPickup_Returns400BR008()
    {
        var pickup = TmsApiClient.PlanningBase;

        var sameTime = await _api.PostAsync("/api/transport-orders", TmsApiClient.OrderRequest(pickup, pickup));
        var earlier = await _api.PostAsync("/api/transport-orders", TmsApiClient.OrderRequest(pickup, pickup.AddHours(-1)));

        await ProblemAssert.HasValidationProblemAsync(sameTime, BusinessRuleIds.DeliveryAfterPickup, "plannedDeliveryDate");
        await ProblemAssert.HasValidationProblemAsync(earlier, BusinessRuleIds.DeliveryAfterPickup, "plannedDeliveryDate");
    }

    [Fact]
    public async Task CreateOrder_NonPositiveValues_Returns400BR009()
    {
        var request = TmsApiClient.OrderRequest(TmsApiClient.PlanningBase, TmsApiClient.PlanningBase.AddDays(1), cargoWeightKg: 0m, distanceKm: -5m);

        var response = await _api.PostAsync("/api/transport-orders", request);

        await ProblemAssert.HasValidationProblemAsync(response, BusinessRuleIds.PositiveValues, "cargoWeightKg", "distanceKm");
    }

    [Fact]
    public async Task CreateOrder_MissingRequiredFields_Returns400WithFieldErrors()
    {
        var response = await _api.PostAsync("/api/transport-orders", new SaveTransportOrderRequest { CargoWeightKg = 1, DistanceKm = 1 });

        await ProblemAssert.HasValidationProblemAsync(
            response, ruleId: null, "customerName", "origin", "destination", "cargoDescription", "plannedPickupDate", "plannedDeliveryDate");
    }

    [Fact]
    public async Task CreateVehicle_NonPositiveCapacity_Returns400BR009()
    {
        var response = await _api.PostAsync("/api/vehicles", new CreateVehicleRequest
        {
            RegistrationNumber = TmsApiClient.NewRegistrationNumber(),
            Manufacturer = "TestMotors",
            Model = "Zero",
            VehicleType = VehicleType.Van,
            MaxCapacityKg = 0m,
        });

        await ProblemAssert.HasValidationProblemAsync(response, BusinessRuleIds.PositiveValues, "maxCapacityKg");
    }

    [Fact]
    public async Task CreateSettlement_NonPositiveRateOrCharge_Returns400BR009_WithoutSettling()
    {
        var response = await _api.SettleRawAsync(DeliveredOrderId, new CreateSettlementRequest
        {
            RatePerKm = 0m,
            AdditionalCharges = [new CreateAdditionalChargeRequest { Description = "Tolls", Amount = -10m }],
        });

        await ProblemAssert.HasValidationProblemAsync(response, BusinessRuleIds.PositiveValues, "ratePerKm", "additionalCharges[0].amount");
        var order = await _api.GetAsync<TransportOrderDto>($"/api/transport-orders/{DeliveredOrderId}");
        Assert.Equal(TransportOrderStatus.Delivered, order.Status);
    }

    [Fact]
    public async Task AvailableVehicles_WithoutCriteriaOrWithInvalidPeriod_Returns400()
    {
        await ProblemAssert.HasValidationProblemAsync(await _api.GetAsync("/api/vehicles/available"), null, "transportOrderId");
        await ProblemAssert.HasValidationProblemAsync(
            await _api.GetAsync("/api/vehicles/available?from=2027-03-02T00:00:00Z&to=2027-03-01T00:00:00Z"),
            BusinessRuleIds.DeliveryAfterPickup,
            "to");
    }

    [Fact]
    public async Task AddTrackingEvent_SystemEventType_Returns400()
    {
        var response = await _api.PostAsync($"/api/shipments/{InTransitShipmentId}/events", new AddTrackingEventRequest
        {
            EventType = TrackingEventType.ShipmentDelivered,
            Location = "Gdańsk",
        });

        await ProblemAssert.HasValidationProblemAsync(response, null, "eventType");
    }

    [Fact]
    public async Task ApproveTwice_Returns409Lifecycle()
    {
        var order = await _api.CreateOrderAsync(TmsApiClient.PlanningBase, TmsApiClient.PlanningBase.AddDays(1));
        await _api.ApproveAsync(order.Id);

        var response = await _api.ApproveRawAsync(order.Id);

        var problem = await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict, BusinessRuleIds.Lifecycle);
        Assert.Contains(order.OrderNumber, problem.GetProperty("detail").GetString());
        var stored = await _api.GetAsync<TransportOrderDto>($"/api/transport-orders/{order.Id}");
        Assert.Equal(TransportOrderStatus.Approved, stored.Status);
    }

    [Fact]
    public async Task UpdateNonDraftOrder_Returns409Lifecycle()
    {
        var response = await _api.Http.PutAsJsonAsync(
            $"/api/transport-orders/{ApprovedOrderId}",
            TmsApiClient.OrderRequest(TmsApiClient.PlanningBase, TmsApiClient.PlanningBase.AddDays(1)),
            TmsApiClient.Json);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict, BusinessRuleIds.Lifecycle);
    }

    [Fact]
    public async Task AddTrackingEvent_ToDeliveredShipment_Returns409Lifecycle()
    {
        var response = await _api.PostAsync($"/api/shipments/{DeliveredShipmentId}/events", new AddTrackingEventRequest
        {
            EventType = TrackingEventType.LocationUpdated,
            Location = "Kraków",
        });

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict, BusinessRuleIds.Lifecycle);
    }

    [Fact]
    public async Task CreateVehicle_DuplicateRegistrationNumber_Returns400()
    {
        var response = await _api.PostAsync("/api/vehicles", new CreateVehicleRequest
        {
            RegistrationNumber = "WE 101TA",
            Manufacturer = "TestMotors",
            Model = "Duplicate",
            VehicleType = VehicleType.Van,
            MaxCapacityKg = 1000m,
        });

        await ProblemAssert.HasValidationProblemAsync(response, null, "registrationNumber");
    }

    [Fact]
    public async Task UpdateReservedVehicle_ToMaintenance_Returns409BR010_AndKeepsStatus()
    {
        const int reservedVehicleId = 9;
        var vehicle = await _api.GetAsync<VehicleDto>($"/api/vehicles/{reservedVehicleId}");

        var response = await _api.Http.PutAsJsonAsync($"/api/vehicles/{reservedVehicleId}", new UpdateVehicleRequest
        {
            RegistrationNumber = vehicle.RegistrationNumber,
            Manufacturer = vehicle.Manufacturer,
            Model = vehicle.Model,
            VehicleType = vehicle.VehicleType,
            MaxCapacityKg = vehicle.MaxCapacityKg,
            Status = VehicleStatus.Maintenance,
        }, TmsApiClient.Json);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict, BusinessRuleIds.VehicleNotInService);
        var stored = await _api.GetAsync<VehicleDto>($"/api/vehicles/{reservedVehicleId}");
        Assert.Equal(VehicleStatus.Reserved, stored.Status);
    }

    [Fact]
    public async Task StartShipment_VehicleStillOnAnotherShipment_Returns409BR003()
    {
        const int vanOnActiveShipmentId = 8;
        var order = await _api.CreateApprovedOrderAsync(TmsApiClient.PlanningBase, TmsApiClient.PlanningBase.AddDays(1));
        await _api.AssignAsync(order.Id, vanOnActiveShipmentId);

        var response = await _api.StartShipmentRawAsync(order.Id);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict, BusinessRuleIds.NoOverlappingReservations);
        var stored = await _api.GetAsync<TransportOrderDto>($"/api/transport-orders/{order.Id}");
        Assert.Equal(TransportOrderStatus.Assigned, stored.Status);
    }

    public static TheoryData<string, string> BusinessRuleConflicts => new()
    {
        { $"/api/transport-orders/{DraftOrderId}/assign-vehicle|{{\"vehicleId\":{AvailableLightTruckId}}}", BusinessRuleIds.AssignOnlyApproved },
        { $"/api/transport-orders/{HeavyApprovedOrderId}/assign-vehicle|{{\"vehicleId\":{SmallVanId}}}", BusinessRuleIds.VehicleCapacity },
        { $"/api/transport-orders/{ApprovedOrderId}/assign-vehicle|{{\"vehicleId\":{MaintenanceVehicleId}}}", BusinessRuleIds.VehicleNotInService },
        { $"/api/transport-orders/{ApprovedOrderId}/start-shipment|", BusinessRuleIds.StartOnlyAssigned },
        { $"/api/transport-orders/{InTransitOrderId}/cancel|", BusinessRuleIds.CancellationRestricted },
        { $"/api/transport-orders/{SettledOrderId}/cancel|", BusinessRuleIds.CancellationRestricted },
        { $"/api/transport-orders/{InTransitOrderId}/settlement|{{\"ratePerKm\":5}}", BusinessRuleIds.SettleOnlyDelivered },
        { $"/api/transport-orders/{SettledOrderId}/settlement|{{\"ratePerKm\":5}}", BusinessRuleIds.SingleSettlement },
        { $"/api/shipments/{DeliveredShipmentId}/deliver|", BusinessRuleIds.Lifecycle },
    };

    [Theory]
    [MemberData(nameof(BusinessRuleConflicts))]
    public async Task BusinessRuleViolation_Returns409WithRuleId(string request, string expectedRuleId)
    {
        var parts = request.Split('|');
        using var content = parts[1].Length == 0
            ? null
            : new StringContent(parts[1], System.Text.Encoding.UTF8, "application/json");

        var response = await _api.Http.PostAsync(parts[0], content);

        await ProblemAssert.HasProblemAsync(response, HttpStatusCode.Conflict, expectedRuleId);
    }
}

