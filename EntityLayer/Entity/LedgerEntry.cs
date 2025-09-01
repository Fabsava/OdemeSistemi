using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class LedgerEntry
{
    [Key]
    public int LedgerEntryId { get; set; }
    public int MerchantId { get; set; }
    public int? PaymentId { get; set; }
    public int? PayoutId { get; set; }

    public decimal Amount { get; set; } = 0m;     // pozitif
    public string Currency { get; set; } = "TL";
    public LedgerSide Side { get; set; } = LedgerSide.Credit;
    public string Account { get; set; } = "Settlement"; // Settlement/Refund/Adjustment
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Merchant Merchant { get; set; } = null!;
    public Payment? Payment { get; set; }
    public Payout? Payout { get; set; }
}