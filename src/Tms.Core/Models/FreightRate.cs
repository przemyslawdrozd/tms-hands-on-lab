using Tms.Core.Enums;

namespace Tms.Core.Models;

public class FreightRate
{
    public int Id { get; set; }

    public VehicleType VehicleType { get; set; }

    public decimal RatePerKm { get; set; }

    public string Currency { get; set; } = Settlement.DefaultCurrency;
}
