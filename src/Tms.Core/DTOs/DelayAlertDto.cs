using Tms.Core.Enums;

namespace Tms.Core.DTOs;

public sealed record DelayAlertDto(
    int Id,
    int TransportOrderId,
    int ShipmentId,
    int SourceEventId,
    string Description,
    DateTime Date,
    DelayAlertStatus Status);
