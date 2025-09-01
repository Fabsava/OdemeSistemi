namespace BusinessLayer.Providers;

public class PayTROptions
{
    public string MerchantId { get; set; } = "";
    public string MerchantKey { get; set; } = "";
    public string MerchantSalt { get; set; } = "";
    public string BaseUrl { get; set; } = "https://www.paytr.com";
    public bool TestMode { get; set; } = false;
}