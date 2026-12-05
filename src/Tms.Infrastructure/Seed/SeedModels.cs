using Tms.Core.Enums;

namespace Tms.Infrastructure.Seed;

// Shapes of database/seed-data/*.json (embedded resources).
internal sealed record FreightRateSeed(int Id, VehicleType VehicleType, decimal RatePerKm, string Currency);

internal sealed record VehicleSeed(
    int Id,
    string RegistrationNumber,
    string Manufacturer,
    string Model,
    VehicleType VehicleType,
    decimal MaxCapacityKg,
    VehicleStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt);

internal sealed record TransportOrderSeed(
    int Id,
    string OrderNumber,
    string CustomerName,
    string Origin,
    string Destination,
    string CargoDescription,
    decimal CargoWeightKg,
    decimal DistanceKm,
    DateTime PlannedPickupDate,
    DateTime PlannedDeliveryDate,
    int? AssignedVehicleId,
    TransportOrderStatus Status,
    string? CancellationReason,
    DateTime CreatedAt,
    DateTime UpdatedAt);

internal sealed record VehicleReservationSeed(
    int Id,
    int VehicleId,
    int TransportOrderId,
    DateTime StartsAt,
    DateTime EndsAt,
    ReservationStatus Status,
    DateTime CreatedAt,
    DateTime? ReleasedAt);

internal sealed record ShipmentSeed(
    int Id,
    int TransportOrderId,
    int VehicleId,
    ShipmentStatus Status,
    DateTime StartedAt,
    DateTime? DeliveredAt);

internal sealed record TrackingEventSeed(
    int Id,
    int ShipmentId,
    TrackingEventType EventType,
    string Location,
    string Description,
    DateTime Timestamp);

internal sealed record SettlementSeed(
    int Id,
    int TransportOrderId,
    decimal RatePerKm,
    DateTime CreatedAt,
    IReadOnlyList<AdditionalChargeSeed> AdditionalCharges);

internal sealed record AdditionalChargeSeed(int Id, string Description, decimal Amount);
