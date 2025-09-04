using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class InstallmentPayment
{
    [Key]
    public int InstallmentPaymentId { get; set; }
    public int PaymentId { get; set; }
    public int InstallmentItemId { get; set; }
    public decimal Amount { get; set; }
    public DateTime AppliedAt { get; set; } = DateTime.Now;
}