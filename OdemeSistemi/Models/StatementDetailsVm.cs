using EntityLayer.Entity;

namespace OdemeSistemi.Models;

public class StatementDetailsVm
{
    public MonthlyStatement Statement { get; set; } = new();
    public List<MonthlyStatementLine> Lines { get; set; } = new();
}