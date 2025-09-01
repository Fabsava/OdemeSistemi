using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class PaymentLink
{
    [Key]
    public int PaymentLinkId { get; set; }
    public int MerchantId { get; set; }
    public string Slug { get; set; } = "";        // public url anahtarı
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "TL";
    public string Description { get; set; } = "";
    public DateTime? ExpiresAt { get; set; }
    public int MaxUses { get; set; } = 0;         // 0 = limitsiz
    public int Uses { get; set; } = 0;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Merchant Merchant { get; set; }
}