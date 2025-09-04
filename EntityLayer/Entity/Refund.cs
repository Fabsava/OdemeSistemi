using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class Refund
{
    [Key]
    public int RefundId { get; set; }
    public int PaymentId { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = "Pending"; // Success/Failed/Pending
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Payment Payment { get; set; }
}