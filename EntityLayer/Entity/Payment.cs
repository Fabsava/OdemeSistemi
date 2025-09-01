using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class Payment
{
    [Key]
    public int PaymentId { get; set; }
    public int UserId { get; set; }
    public int MerchantId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "TL"; // PayTR 'TL' kullanıyor
    public string Status { get; set; } = "Pending"; // Pending/Success/Failed/Canceled
    public string PaymentMethod { get; set; } = "Kart";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }

    // NEW — PayTR entegrasyonu için:
    public string? ProviderTransactionId { get; set; } // Onaydan sonra gelir
    public string? ProviderToken { get; set; }         // iFrame token
    public string MerchantOid { get; set; } = "";      // Alfasayısal, max 64

    // Navs
    public ApplicationUser User { get; set; }
    public Merchant Merchant { get; set; }
    public PaymentDetail PaymentDetail { get; set; }
    public ICollection<TransactionLog> TransactionLogs { get; set; }
}