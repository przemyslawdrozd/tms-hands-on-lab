using Tms.Core.Enums;

namespace Tms.Core.Models;

public class Shipment
{
    public int Id { get; set; }

    public int TransportOrderId { get; set; }

    public TransportOrder? TransportOrder { get; set; }

    public int VehicleId { get; set; }

    public Vehicle? Vehicle { get; set; }

    public ShipmentStatus Status { get; set; } = ShipmentStatus.InTransit;

    public DateTime StartedAt { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public ICollection<TrackingEvent> TrackingEvents { get; set; } = new List<TrackingEvent>();

    public ICollection<DelayAlert> DelayAlerts { get; set; } = new List<DelayAlert>();
}
