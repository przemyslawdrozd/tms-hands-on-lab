using Tms.Core.Enums;

namespace Tms.Core.Models;

public class TrackingEvent
{
    public int Id { get; set; }

    public int ShipmentId { get; set; }

    public Shipment? Shipment { get; set; }

    public TrackingEventType EventType { get; set; }

    public string Location { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTime Timestamp { get; set; }

    public DelayAlert? DelayAlert { get; set; }
}
