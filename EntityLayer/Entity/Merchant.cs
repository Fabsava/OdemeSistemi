using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class Merchant
{
    [Key]
    public int MerchantId { get; set; }
    public string MerchantName { get; set; }
    public string ApiKey { get; set; }      // genel amaçlı (Iyzico/Stripe vb.)
    public string CallbackUrl { get; set; } // PayTR Step2 server-to-server callback
    public string? OkUrl { get; set; }      // müşteri başarılı yönlendirme
    public string? FailUrl { get; set; }    // müşteri başarısız yönlendirme
    public int ProviderType { get; set; }   // (int)PaymentProviderType
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public string? NotificationEmail { get; set; }  // Ödeme olduğunda bilgilendirilecek e-posta
    public bool NotifyOnPayment { get; set; } = true;

    public decimal FeeRatePercent { get; set; } = 2.90m; // %2.90
    public decimal FixedFee { get; set; } = 0.49m;       // 0.49 TL
    public string? SettlementIban { get; set; }
    public int SubscriptionId { get; set; }           // zorunlu
    public Subscription Subscription { get; set; } = null!;
    public ICollection<Payment> Payments { get; set; }
}