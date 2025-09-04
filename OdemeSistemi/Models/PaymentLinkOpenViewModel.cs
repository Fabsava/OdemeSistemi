namespace OdemeSistemi.Models;

public class PaymentLinkOpenViewModel
{
    public int PaymentId { get; set; }
    public string Slug { get; set; } = "";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "TL";
    public string Html { get; set; } = ""; 
}