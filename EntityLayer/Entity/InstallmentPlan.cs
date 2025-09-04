using System.ComponentModel.DataAnnotations;
using EntityLayer.Enum;

namespace EntityLayer.Entity;

public class InstallmentPlan
{
    [Key]
    public int InstallmentPlanId { get; set; }

    // Hangi faturaya bağlı?
    public int InvoiceId { get; set; }

    // Ana tutar
    public decimal Principal { get; set; }

    // Aylık oran (0.025 => %2.5/ay). 0 ise faizsiz
    public decimal MonthlyRate { get; set; }

    // Kaç taksit
    public int InstallmentCount { get; set; }

    // Kaç ay erteleme (0=hemen)
    public int DeferMonths { get; set; }

    // Peşin ödeme indirimi opsiyonel
    public decimal UpfrontDiscountPercent { get; set; } // 0..100
    public DateTime? UpfrontDiscountUntil { get; set; }

    public InstallmentPlanType PlanType { get; set; } = InstallmentPlanType.Equal;
    public string Currency { get; set; } = "TL";

    public string Status { get; set; } = "Active"; // Active/Closed
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}