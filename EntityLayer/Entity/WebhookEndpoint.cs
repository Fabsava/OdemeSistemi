using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class WebhookEndpoint
{
    [Key]
    public int WebhookEndpointId { get; set; }
    public int MerchantId { get; set; }
    public string Url { get; set; } = "";
    public string Secret { get; set; } = "";      // HMAC imzası için
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Merchant Merchant { get; set; }
}