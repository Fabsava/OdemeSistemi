using System.ComponentModel.DataAnnotations;

namespace OdemeSistemi.Models;

public class CreatePaymentViewModel
{
    [Display(Name = "İşyeri (Merchant)")]
    [Required]
    public int MerchantId { get; set; }

    [Display(Name = "Tutar")]
    [Range(0.01, 999999)]
    public decimal Amount { get; set; }

    [Display(Name = "Müşteri E-postası")]
    [EmailAddress]
    [Required]
    public string CustomerEmail { get; set; } = "";
}