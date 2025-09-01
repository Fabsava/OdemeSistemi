using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class MerchantApiKey
{
    [Key]
    public int MerchantApiKeyId { get; set; }
    public int MerchantId { get; set; }
    public string KeyHash { get; set; } = "";     // SHA256 hash
    public string DisplayName { get; set; } = "Varsayılan Anahtar";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Merchant Merchant { get; set; }
}