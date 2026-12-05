namespace Tms.Core.DTOs;

public sealed record SettlementDto
{
    public int Id { get; init; }
    public int TransportOrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public decimal DistanceKm { get; init; }
    public decimal RatePerKm { get; init; }
    public decimal BaseCost { get; init; }
    public decimal AdditionalChargesTotal { get; init; }
    public decimal TotalCost { get; init; }
    public string Currency { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public IReadOnlyList<AdditionalChargeDto> AdditionalCharges { get; init; } = [];
}

public sealed record AdditionalChargeDto
{
    public int Id { get; init; }
    public string Description { get; init; } = string.Empty;
    public decimal Amount { get; init; }
}

public sealed record CreateSettlementRequest
{
    /// <summary>Optional; defaults to the freight rate of the assigned vehicle's type.</summary>
    public decimal? RatePerKm { get; init; }

    public IReadOnlyList<CreateAdditionalChargeRequest>? AdditionalCharges { get; init; }
}

public sealed record CreateAdditionalChargeRequest
{
    public string? Description { get; init; }
    public decimal Amount { get; init; }
}
