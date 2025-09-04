namespace OdemeSistemi.Models;

public class StatementsIndexVm
{
    public List<string> MerchantNames { get; set; } = new();
    public int DefaultYear { get; set; } = System.DateTime.Now.Year;
    public int DefaultMonth { get; set; } = System.DateTime.Now.Month;
}