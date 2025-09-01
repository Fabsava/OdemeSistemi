using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class PaymentDetail
{
    [Key]
    public int PaymentDetailId { get; set; }
    public int PaymentId { get; set; }
    public string CardHolderName { get; set; }
    public string CardNumberMasked { get; set; }
    public string ExpiryMonth { get; set; }
    public string ExpiryYear { get; set; }
    public string CvvHash { get; set; }

    // Navigation
    public Payment Payment { get; set; }
}