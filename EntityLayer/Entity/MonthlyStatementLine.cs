namespace EntityLayer.Entity;

public class MonthlyStatementLine
{
    public int MonthlyStatementLineId { get; set; }
    public int MonthlyStatementId { get; set; }

    public int InvoiceId { get; set; }
    public string Description { get; set; } = "";

    public DateTime InvoiceDate { get; set; }
    public DateTime? DueDate { get; set; }

    public decimal Amount { get; set; }
}