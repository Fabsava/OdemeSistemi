using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class Payout
{
    [Key]
    public int PayoutId { get; set; }
    public int MerchantId { get; set; }
    public decimal Amount { get; set; }   
    public string Currency { get; set; } = "TL";
    public string Iban { get; set; } = ""; 
    public string Status { get; set; } = "Scheduled"; 
    public string? Reference { get; set; }      
    public DateTime ScheduledAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }

    public Merchant Merchant { get; set; } = null!;
    public ICollection<LedgerEntry> Entries { get; set; } = new List<LedgerEntry>();
}