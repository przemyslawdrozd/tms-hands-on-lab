using Tms.Core.Enums;

namespace Tms.Core.DTOs;

public sealed record TransportOrderDto
{
    public int Id { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string Origin { get; init; } = string.Empty;
    public string Destination { get; init; } = string.Empty;
    public string CargoDescription { get; init; } = string.Empty;
    public decimal CargoWeightKg { get; init; }
    public decimal DistanceKm { get; init; }
    public DateTime PlannedPickupDate { get; init; }
    public DateTime PlannedDeliveryDate { get; init; }
    public int? AssignedVehicleId { get; init; }
    public string? AssignedVehicleRegistration { get; init; }
    public TransportOrderStatus Status { get; init; }
    public string? CancellationReason { get; init; }
    public int? ShipmentId { get; init; }
    public int? SettlementId { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

/// <summary>Body of POST and PUT /api/transport-orders.</summary>
public sealed record SaveTransportOrderRequest
{
    public string? CustomerName { get; init; }
    public string? Origin { get; init; }
    public string? Destination { get; init; }
    public string? CargoDescription { get; init; }
    public decimal CargoWeightKg { get; init; }
    public decimal DistanceKm { get; init; }
    public DateTime? PlannedPickupDate { get; init; }
    public DateTime? PlannedDeliveryDate { get; init; }
}

public sealed record AssignVehicleRequest
{
    public int VehicleId { get; init; }
}

public sealed record CancelTransportOrderRequest
{
    public string? Reason { get; init; }
}
