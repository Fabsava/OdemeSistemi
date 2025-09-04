using System.ComponentModel.DataAnnotations;

namespace EntityLayer.Entity;

public class InstallmentItem
{
    [Key]
    public int InstallmentItemId { get; set; }
    public int InstallmentPlanId { get; set; }

    public int No { get; set; }             // 1..N
    public DateTime DueDate { get; set; }

    public decimal Principal { get; set; }  // bu taksitteki ana para
    public decimal Interest { get; set; }   // bu taksitteki faiz (gelecek için silinebilir)
    public decimal Fee { get; set; }        // opsiyonel ücret (0 olabilir)

    public decimal PaidAmount { get; set; } // toplam ödenen
    public DateTime? PaidAt { get; set; }

    public string Status { get; set; } = "Unpaid"; // Unpaid/PartiallyPaid/Paid/Overdue

    public decimal Total => Principal + Interest + Fee;
    public decimal Remaining => Math.Max(0, Total - PaidAmount);
}