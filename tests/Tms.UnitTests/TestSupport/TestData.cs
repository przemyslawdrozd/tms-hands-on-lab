using Tms.Core.DTOs;
using Tms.Core.Enums;
using Tms.Core.Models;

namespace Tms.UnitTests.TestSupport;

/// <summary>Small builders producing valid entities / requests; tests override only what matters.</summary>
public static class TestData
{
    public static readonly DateTime Now = new(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
    public static readonly DateTime Pickup = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
    public static readonly DateTime Delivery = Pickup.AddDays(2);

    private static int _sequence;

    private static int Next() => Interlocked.Increment(ref _sequence);

    public static Vehicle Vehicle(
        VehicleStatus status = VehicleStatus.Available,
        decimal maxCapacityKg = 10_000m,
        VehicleType type = VehicleType.HeavyTruck) => new()
        {
            RegistrationNumber = $"WT{Next():D5}",
            Manufacturer = "Volvo",
            Model = "FH16",
            VehicleType = type,
            MaxCapacityKg = maxCapacityKg,
            Status = status,
            Version = 1,
            CreatedAt = Now,
            UpdatedAt = Now,
        };

    public static TransportOrder Order(
        TransportOrderStatus status = TransportOrderStatus.Approved,
        decimal cargoWeightKg = 5_000m,
        decimal distanceKm = 350m,
        DateTime? pickup = null,
        DateTime? delivery = null,
        Vehicle? assignedVehicle = null) => new()
        {
            OrderNumber = $"TO-TEST-{Next():D5}",
            CustomerName = "Acme Sp. z o.o.",
            Origin = "Warszawa",
            Destination = "Gdańsk",
            CargoDescription = "Pallets",
            CargoWeightKg = cargoWeightKg,
            DistanceKm = distanceKm,
            PlannedPickupDate = pickup ?? Pickup,
            PlannedDeliveryDate = delivery ?? (pickup ?? Pickup).AddDays(2),
            Status = status,
            AssignedVehicle = assignedVehicle,
            CreatedAt = Now,
            UpdatedAt = Now,
        };

    public static SaveTransportOrderRequest OrderRequest() => new()
    {
        CustomerName = "Acme Sp. z o.o.",
        Origin = "Warszawa",
        Destination = "Gdańsk",
        CargoDescription = "Pallets",
        CargoWeightKg = 5_000m,
        DistanceKm = 350m,
        PlannedPickupDate = Pickup,
        PlannedDeliveryDate = Delivery,
    };

    public static CreateVehicleRequest VehicleRequest() => new()
    {
        RegistrationNumber = $"wn {Next():D5}",
        Manufacturer = "Scania",
        Model = "R450",
        VehicleType = VehicleType.HeavyTruck,
        MaxCapacityKg = 24_000m,
    };

    public static UpdateVehicleRequest UpdateRequest(Vehicle vehicle) => new()
    {
        RegistrationNumber = vehicle.RegistrationNumber,
        Manufacturer = vehicle.Manufacturer,
        Model = vehicle.Model,
        VehicleType = vehicle.VehicleType,
        MaxCapacityKg = vehicle.MaxCapacityKg,
        Status = vehicle.Status,
    };
}
