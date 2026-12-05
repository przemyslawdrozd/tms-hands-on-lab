using Tms.Core.DTOs;
using Tms.Core.Models;

namespace Tms.Core.Services;

/// <summary>Entity → DTO mapping (navigation properties must be loaded by the caller).</summary>
public static class DtoMapper
{
    public static TransportOrderDto ToDto(this TransportOrder o) => new()
    {
        Id = o.Id,
        OrderNumber = o.OrderNumber,
        CustomerName = o.CustomerName,
        Origin = o.Origin,
        Destination = o.Destination,
        CargoDescription = o.CargoDescription,
        CargoWeightKg = o.CargoWeightKg,
        DistanceKm = o.DistanceKm,
        PlannedPickupDate = o.PlannedPickupDate,
        PlannedDeliveryDate = o.PlannedDeliveryDate,
        AssignedVehicleId = o.AssignedVehicleId,
        AssignedVehicleRegistration = o.AssignedVehicle?.RegistrationNumber,
        Status = o.Status,
        CancellationReason = o.CancellationReason,
        ShipmentId = o.Shipment?.Id,
        SettlementId = o.Settlement?.Id,
        CreatedAt = o.CreatedAt,
        UpdatedAt = o.UpdatedAt,
    };

    public static VehicleDto ToDto(this Vehicle v) => new()
    {
        Id = v.Id,
        RegistrationNumber = v.RegistrationNumber,
        Manufacturer = v.Manufacturer,
        Model = v.Model,
        VehicleType = v.VehicleType,
        MaxCapacityKg = v.MaxCapacityKg,
        Status = v.Status,
        CreatedAt = v.CreatedAt,
        UpdatedAt = v.UpdatedAt,
    };

    public static VehicleReservationDto ToDto(this VehicleReservation r) => new()
    {
        Id = r.Id,
        VehicleId = r.VehicleId,
        TransportOrderId = r.TransportOrderId,
        OrderNumber = r.TransportOrder?.OrderNumber ?? string.Empty,
        StartsAt = r.StartsAt,
        EndsAt = r.EndsAt,
        Status = r.Status,
        CreatedAt = r.CreatedAt,
        ReleasedAt = r.ReleasedAt,
    };

    public static ShipmentDto ToDto(this Shipment s)
    {
        var lastEvent = s.TrackingEvents
            .OrderBy(e => e.Timestamp)
            .ThenBy(e => e.Id)
            .LastOrDefault();

        return new ShipmentDto
        {
            Id = s.Id,
            TransportOrderId = s.TransportOrderId,
            OrderNumber = s.TransportOrder?.OrderNumber ?? string.Empty,
            CustomerName = s.TransportOrder?.CustomerName ?? string.Empty,
            VehicleId = s.VehicleId,
            VehicleRegistration = s.Vehicle?.RegistrationNumber ?? string.Empty,
            Origin = s.TransportOrder?.Origin ?? string.Empty,
            Destination = s.TransportOrder?.Destination ?? string.Empty,
            Status = s.Status,
            StartedAt = s.StartedAt,
            DeliveredAt = s.DeliveredAt,
            LastEventType = lastEvent?.EventType,
            LastEventAt = lastEvent?.Timestamp,
        };
    }

    public static TrackingEventDto ToDto(this TrackingEvent e) => new()
    {
        Id = e.Id,
        ShipmentId = e.ShipmentId,
        EventType = e.EventType,
        Location = e.Location,
        Description = e.Description,
        Timestamp = e.Timestamp,
    };

    public static SettlementDto ToDto(this Settlement s) => new()
    {
        Id = s.Id,
        TransportOrderId = s.TransportOrderId,
        OrderNumber = s.TransportOrder?.OrderNumber ?? string.Empty,
        CustomerName = s.TransportOrder?.CustomerName ?? string.Empty,
        DistanceKm = s.DistanceKm,
        RatePerKm = s.RatePerKm,
        BaseCost = s.BaseCost,
        AdditionalChargesTotal = s.AdditionalChargesTotal,
        TotalCost = s.TotalCost,
        Currency = s.Currency,
        CreatedAt = s.CreatedAt,
        AdditionalCharges = s.AdditionalCharges
            .OrderBy(c => c.Id)
            .Select(c => new AdditionalChargeDto { Id = c.Id, Description = c.Description, Amount = c.Amount })
            .ToList(),
    };
}
