using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EntityLayer.Entity;

public class MonthlyStatement
{
    [Key]
    public int MonthlyStatementId { get; set; }
    public int MerchantId { get; set; }
    public int UserId { get; set; }

    public int Year { get; set; }
    public int Month { get; set; } // 1..12

    public string Status { get; set; } = "Draft"; // Draft, Issued, Paid, Canceled
    public string Currency { get; set; } = "TL";

    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Surcharge { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? IssuedAt { get; set; }
    public DateTime? PaidAt { get; set; }

    public string? StatementNo { get; set; } // insan okunur numara (MS-2025-09-0001 gibi)

    [NotMapped]
    public decimal Total => Subtotal - Discount + Surcharge;
}