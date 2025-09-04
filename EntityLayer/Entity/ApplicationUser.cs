using Microsoft.AspNetCore.Identity;

namespace EntityLayer.Entity;

public class ApplicationUser : IdentityUser<int>
{
    public string FullName { get; set; }  
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public bool IsCompany { get; set; } = false; 
    public string CompanyName { get; set; } = "Bireysel";
    public ICollection<Payment> Payments { get; set; }
    public bool MustChangePassword { get; set; } = false;
    public int? SubscriptionId { get; set; }
    public Subscription? Subscription { get; set; }
    public bool IsTenantAdmin { get; set; } = false;
}