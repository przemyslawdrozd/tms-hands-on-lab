namespace Tms.Core.DTOs;

public sealed record DashboardSummaryDto
{
    public int TotalTransportOrders { get; init; }
    public int DraftOrders { get; init; }
    public int ApprovedOrders { get; init; }
    public int ActiveShipments { get; init; }
    public int DeliveredShipments { get; init; }
    public int AvailableVehicles { get; init; }
    public decimal TotalTransportCosts { get; init; }
    public string Currency { get; init; } = string.Empty;
    public IReadOnlyList<TransportOrderDto> RecentTransportOrders { get; init; } = [];
}
