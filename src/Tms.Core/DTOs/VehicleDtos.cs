using Tms.Core.Enums;

namespace Tms.Core.DTOs;

public sealed record VehicleDto
{
    public int Id { get; init; }
    public string RegistrationNumber { get; init; } = string.Empty;
    public string Manufacturer { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public VehicleType VehicleType { get; init; }
    public decimal MaxCapacityKg { get; init; }
    public VehicleStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

/// <summary>New vehicles always start with status Available.</summary>
public sealed record CreateVehicleRequest
{
    public string? RegistrationNumber { get; init; }
    public string? Manufacturer { get; init; }
    public string? Model { get; init; }
    public VehicleType? VehicleType { get; init; }
    public decimal MaxCapacityKg { get; init; }
}

public sealed record UpdateVehicleRequest
{
    public string? RegistrationNumber { get; init; }
    public string? Manufacturer { get; init; }
    public string? Model { get; init; }
    public VehicleType? VehicleType { get; init; }
    public decimal MaxCapacityKg { get; init; }
    public VehicleStatus? Status { get; init; }
}

public sealed record VehicleReservationDto
{
    public int Id { get; init; }
    public int VehicleId { get; init; }
    public int TransportOrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public DateTime StartsAt { get; init; }
    public DateTime EndsAt { get; init; }
    public ReservationStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ReleasedAt { get; init; }
}
