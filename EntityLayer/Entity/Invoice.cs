using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class Invoice
{
    [Key]
    public int InvoiceId { get; set; }
    public int MerchantId { get; set; }           // faturayı kesen firma
    public int UserId { get; set; }               // faturanın sahibi kullanıcı
    public int? PaymentId { get; set; }           // ödendiyse bağlanır
    public DateTime? DueDate { get; set; }
    public string Title { get; set; } = "Fatura";
    public decimal Total { get; set; }
    public string Currency { get; set; } = "TL";
    public string Status { get; set; } = "Unpaid"; // Unpaid / Paid / Cancelled
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Merchant Merchant { get; set; }
    public ApplicationUser User { get; set; }
    public Payment? Payment { get; set; }
    public ICollection<InvoiceItem> Items { get; set; } = new List<InvoiceItem>();
}