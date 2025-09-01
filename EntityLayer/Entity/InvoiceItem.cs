using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class InvoiceItem
{
    [Key]
    public int InvoiceItemId { get; set; }
    public int InvoiceId { get; set; }

    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    public Invoice Invoice { get; set; }
}