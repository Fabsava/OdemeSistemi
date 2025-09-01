using System.ComponentModel.DataAnnotations;

namespace OdemeSistemi.Models;

public class InvoiceItemInputVm
{
    [Required] public string Name { get; set; } = "";
    [Range(1, int.MaxValue)] public int Quantity { get; set; } = 1;
    [Range(typeof(decimal), "0.01", "9999999999")] public decimal UnitPrice { get; set; } = 0m;
}

public class MerchantCreateInvoiceVm
{
    [Required] public int MerchantId { get; set; }
    [Required, EmailAddress] public string CustomerEmail { get; set; } = "";
    [Required] public string Title { get; set; } = "Hizmet Bedeli";
    public string Currency { get; set; } = "TL";

    // en az bir kalem
    public List<InvoiceItemInputVm> Items { get; set; } = new()
    {
        new InvoiceItemInputVm()
    };
}