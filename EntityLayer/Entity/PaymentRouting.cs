using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class PaymentRouting
{
    [Key]
    public int PaymentRoutingId { get; set; }
    public int PaymentId { get; set; }
    public int? InvoiceId { get; set; }            // klasik senaryoda da kullanabilirsin
    public int? InstallmentPlanId { get; set; }    // taksit plan hedefi
    public int? TargetInstallmentItemId { get; set; } // tek bir taksidi nişanlamak istersen
    public decimal IntendedAmount { get; set; }    // yönlendirme anındaki tutar
    public int? StatementId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}