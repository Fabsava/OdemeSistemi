using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class Subscription
{
    [Key]
    public int SubscriptionId { get; set; }
    public string Name { get; set; } = "";  
    public int MaxMerchants { get; set; } = 10;  
    public int MaxUsers { get; set; } = 30; 
    public DateTime StartAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndAt { get; set; } 
    public bool IsActive { get; set; } = true; 
    public string? Notes { get; set; }

    public ICollection<ApplicationUser> Users { get; set; } = new List<ApplicationUser>();
    public ICollection<Merchant> Merchants { get; set; } = new List<Merchant>();
}