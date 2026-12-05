using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tms.Core.DTOs;
using Tms.Core.Enums;

namespace Tms.IntegrationTests.Infrastructure;

/// <summary>Thin typed driver over the HTTP API used by the integration tests.</summary>
public sealed class TmsApiClient(HttpClient http)
{
    /// <summary>Base for planned dates of orders created by tests (far from the seeded periods).</summary>
    public static readonly DateTime PlanningBase = new(2027, 3, 1, 8, 0, 0, DateTimeKind.Utc);

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public HttpClient Http { get; } = http;

    public Task<HttpResponseMessage> GetAsync(string url) => Http.GetAsync(url);

    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) =>
        body is null ? Http.PostAsync(url, content: null) : Http.PostAsJsonAsync(url, body, Json);

    public static SaveTransportOrderRequest OrderRequest(
        DateTime pickup,
        DateTime delivery,
        decimal cargoWeightKg = 1000m,
        decimal distanceKm = 250m) => new()
        {
            CustomerName = "Integration Test Logistics",
            Origin = "Wrocław",
            Destination = "Poznań",
            CargoDescription = "Pallets with test goods",
            CargoWeightKg = cargoWeightKg,
            DistanceKm = distanceKm,
            PlannedPickupDate = pickup,
            PlannedDeliveryDate = delivery,
        };

    public static string NewRegistrationNumber() => "IT " + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    public async Task<VehicleDto> CreateVehicleAsync(
        VehicleType type = VehicleType.LightTruck,
        decimal maxCapacityKg = 6000m)
    {
        var response = await PostAsync("/api/vehicles", new CreateVehicleRequest
        {
            RegistrationNumber = NewRegistrationNumber(),
            Manufacturer = "TestMotors",
            Model = "IT-1",
            VehicleType = type,
            MaxCapacityKg = maxCapacityKg,
        });
        return await ReadAsync<VehicleDto>(response, HttpStatusCode.Created);
    }

    public async Task<TransportOrderDto> CreateOrderAsync(SaveTransportOrderRequest request) =>
        await ReadAsync<TransportOrderDto>(await PostAsync("/api/transport-orders", request), HttpStatusCode.Created);

    public Task<TransportOrderDto> CreateOrderAsync(DateTime pickup, DateTime delivery, decimal cargoWeightKg = 1000m) =>
        CreateOrderAsync(OrderRequest(pickup, delivery, cargoWeightKg));

    public async Task<TransportOrderDto> ApproveAsync(int orderId) =>
        await ReadAsync<TransportOrderDto>(await ApproveRawAsync(orderId), HttpStatusCode.OK);

    public Task<HttpResponseMessage> ApproveRawAsync(int orderId) => PostAsync($"/api/transport-orders/{orderId}/approve");

    public async Task<TransportOrderDto> CreateApprovedOrderAsync(DateTime pickup, DateTime delivery, decimal cargoWeightKg = 1000m)
    {
        var order = await CreateOrderAsync(pickup, delivery, cargoWeightKg);
        return await ApproveAsync(order.Id);
    }

    public Task<HttpResponseMessage> AssignRawAsync(int orderId, int vehicleId) =>
        PostAsync($"/api/transport-orders/{orderId}/assign-vehicle", new AssignVehicleRequest { VehicleId = vehicleId });

    public async Task<TransportOrderDto> AssignAsync(int orderId, int vehicleId) =>
        await ReadAsync<TransportOrderDto>(await AssignRawAsync(orderId, vehicleId), HttpStatusCode.OK);

    public Task<HttpResponseMessage> StartShipmentRawAsync(int orderId) =>
        PostAsync($"/api/transport-orders/{orderId}/start-shipment");

    public async Task<ShipmentDto> StartShipmentAsync(int orderId) =>
        await ReadAsync<ShipmentDto>(await StartShipmentRawAsync(orderId), HttpStatusCode.Created);

    public async Task<TrackingEventDto> AddEventAsync(int shipmentId, AddTrackingEventRequest request) =>
        await ReadAsync<TrackingEventDto>(await PostAsync($"/api/shipments/{shipmentId}/events", request), HttpStatusCode.Created);

    public async Task<ShipmentDto> DeliverAsync(int shipmentId, DeliverShipmentRequest? request = null) =>
        await ReadAsync<ShipmentDto>(await PostAsync($"/api/shipments/{shipmentId}/deliver", request), HttpStatusCode.OK);

    public Task<HttpResponseMessage> SettleRawAsync(int orderId, CreateSettlementRequest? request = null) =>
        PostAsync($"/api/transport-orders/{orderId}/settlement", request);

    public async Task<SettlementDto> SettleAsync(int orderId, CreateSettlementRequest? request = null) =>
        await ReadAsync<SettlementDto>(await SettleRawAsync(orderId, request), HttpStatusCode.Created);

    public async Task<T> GetAsync<T>(string url) => await ReadAsync<T>(await GetAsync(url), HttpStatusCode.OK);

    public Task<DashboardSummaryDto> GetDashboardAsync() => GetAsync<DashboardSummaryDto>("/api/dashboard/summary");

    /// <summary>Creates a vehicle and an order and drives it through the lifecycle up to a Delivered shipment.</summary>
    public async Task<(TransportOrderDto Order, VehicleDto Vehicle, ShipmentDto Shipment)> CreateDeliveredOrderAsync(
        decimal distanceKm = 250m,
        VehicleType vehicleType = VehicleType.LightTruck)
    {
        var vehicle = await CreateVehicleAsync(vehicleType);
        var order = await CreateOrderAsync(OrderRequest(PlanningBase, PlanningBase.AddDays(1), distanceKm: distanceKm));
        await ApproveAsync(order.Id);
        await AssignAsync(order.Id, vehicle.Id);
        var shipment = await StartShipmentAsync(order.Id);
        shipment = await DeliverAsync(shipment.Id);
        return (order, vehicle, shipment);
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        await AssertStatusAsync(response, expectedStatus);
        var value = await response.Content.ReadFromJsonAsync<T>(Json);
        Assert.NotNull(value);
        return value;
    }

    public static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        if (response.StatusCode != expectedStatus)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Fail($"Expected HTTP {(int)expectedStatus} {expectedStatus} but got {(int)response.StatusCode} {response.StatusCode}: {body}");
        }
    }
}
