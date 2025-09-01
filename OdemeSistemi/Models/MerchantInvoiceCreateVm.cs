using System.ComponentModel.DataAnnotations;

namespace OdemeSistemi.Models;

public class MerchantInvoiceCreateVm
{
    [Required] public int MerchantId { get; set; }

    [Required, EmailAddress]
    public string CustomerEmail { get; set; } = "";

    public string? CustomerName { get; set; }

    [Required] public string Title { get; set; } = "Hizmet Bedeli";

    // Tek kalemlik basit form (gerekirse çok kaleme genişletiriz)
    [Required] public string ItemName { get; set; } = "Hizmet";
    [Range(1, int.MaxValue)] public int Quantity { get; set; } = 1;
    [Range(0.01, double.MaxValue)] public decimal UnitPrice { get; set; } = 500m;

    public string Currency { get; set; } = "TL";
}