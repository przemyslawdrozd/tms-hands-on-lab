namespace Tms.Core.Models;

public class Settlement
{
    public const string DefaultCurrency = "PLN";

    public int Id { get; set; }

    public int TransportOrderId { get; set; }

    public TransportOrder? TransportOrder { get; set; }

    public decimal DistanceKm { get; set; }

    public decimal RatePerKm { get; set; }

    public decimal BaseCost { get; set; }

    public decimal AdditionalChargesTotal { get; set; }

    public decimal TotalCost { get; set; }

    public string Currency { get; set; } = DefaultCurrency;

    public DateTime CreatedAt { get; set; }

    public ICollection<AdditionalCharge> AdditionalCharges { get; set; } = new List<AdditionalCharge>();

    /// <summary>Money rounding used across the system.</summary>
    public static decimal RoundMoney(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
