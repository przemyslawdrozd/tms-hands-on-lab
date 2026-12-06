using Tms.Core.Enums;

namespace Tms.Core.Models;

public class DelayAlert
{
    public int Id { get; set; }

    public int TransportOrderId { get; set; }

    public TransportOrder? TransportOrder { get; set; }

    public int ShipmentId { get; set; }

    public Shipment? Shipment { get; set; }

    public int SourceEventId { get; set; }

    public TrackingEvent? SourceEvent { get; set; }

    public string Description { get; set; } = string.Empty;

    public DateTime Date { get; set; }

    public DelayAlertStatus Status { get; set; } = DelayAlertStatus.Open;
}
