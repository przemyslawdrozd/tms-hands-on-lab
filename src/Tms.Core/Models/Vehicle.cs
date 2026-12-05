using Tms.Core.Enums;

namespace Tms.Core.Models;

public class Vehicle
{
    public int Id { get; set; }

    public string RegistrationNumber { get; set; } = string.Empty;

    public string Manufacturer { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public VehicleType VehicleType { get; set; }

    public decimal MaxCapacityKg { get; set; }

    public VehicleStatus Status { get; set; } = VehicleStatus.Available;

    /// <summary>Optimistic concurrency token (BR-003). Incremented on every modification.</summary>
    public int Version { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public ICollection<VehicleReservation> Reservations { get; set; } = new List<VehicleReservation>();

    /// <summary>BR-010: vehicles in Maintenance or OutOfService cannot be used.</summary>
    public bool IsInService => Status is not (VehicleStatus.Maintenance or VehicleStatus.OutOfService);

    public void Touch(DateTime now)
    {
        Version++;
        UpdatedAt = now;
    }
}
