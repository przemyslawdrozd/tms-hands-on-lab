using Tms.Core.Enums;

namespace Tms.Core.DTOs;

public sealed record ShipmentDto
{
    public int Id { get; init; }
    public int TransportOrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public int VehicleId { get; init; }
    public string VehicleRegistration { get; init; } = string.Empty;
    public string Origin { get; init; } = string.Empty;
    public string Destination { get; init; } = string.Empty;
    public ShipmentStatus Status { get; init; }
    public DateTime StartedAt { get; init; }
    public DateTime? DeliveredAt { get; init; }
    public TrackingEventType? LastEventType { get; init; }
    public DateTime? LastEventAt { get; init; }
}

public sealed record TrackingEventDto
{
    public int Id { get; init; }
    public int ShipmentId { get; init; }
    public TrackingEventType EventType { get; init; }
    public string Location { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public DateTime Timestamp { get; init; }
}

/// <summary>Only VehicleDeparted, LocationUpdated and ShipmentDelayed may be added manually.</summary>
public sealed record AddTrackingEventRequest
{
    public TrackingEventType? EventType { get; init; }
    public string? Location { get; init; }
    public string? Description { get; init; }
    public DateTime? Timestamp { get; init; }
}

public sealed record TrackingEventRegistrationResult(TrackingEventDto Event, bool Created);

public sealed record DeliverShipmentRequest
{
    public string? Location { get; init; }
    public string? Description { get; init; }
}
