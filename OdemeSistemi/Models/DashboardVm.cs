namespace OdemeSistemi.Models;

public class DashboardVm
{
    public int TotalCount { get; set; }
    public int SuccessCount { get; set; }
    public int FailedCount { get; set; }
    public decimal Volume { get; set; }
    public List<EntityLayer.Entity.Payment> Latest { get; set; } = new();
}