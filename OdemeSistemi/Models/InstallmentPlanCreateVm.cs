namespace OdemeSistemi.Models;

public class InstallmentPlanCreateVm
{
    public int InvoiceId { get; set; }
    public int Months { get; set; } = 3;
    public decimal AnnualRatePct { get; set; } = 24m;   // 24 => %24
    public decimal FeePerInstallment { get; set; } = 0m;
    public DateTime FirstDueDate { get; set; } = DateTime.Today.AddMonths(1);
}