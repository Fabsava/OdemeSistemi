using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class TransactionLog
{
    [Key]
    public int TransactionLogId { get; set; }
    public int PaymentId { get; set; }
    public string Message { get; set; }
    public DateTime LogDate { get; set; } = DateTime.Now;

    // Navigation
    public Payment Payment { get; set; }
}