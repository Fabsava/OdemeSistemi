using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class MerchantMember
{
    [Key]
    public int MerchantMemberId { get; set; }
    public int MerchantId { get; set; }
    public int UserId { get; set; }

    public string Role { get; set; } = "Staff";
    public bool IsActive { get; set; } = true;

    public Merchant Merchant { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}