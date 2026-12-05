namespace Tms.Core.Models;

public class AdditionalCharge
{
    public int Id { get; set; }

    public int SettlementId { get; set; }

    public Settlement? Settlement { get; set; }

    public string Description { get; set; } = string.Empty;

    public decimal Amount { get; set; }
}
