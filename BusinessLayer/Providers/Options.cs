namespace BusinessLayer.Providers;

public class Options
{
    public class IyzicoOptions
    {
        public string ApiKey { get; set; } = "";
        public string SecretKey { get; set; } = "";
        public string BaseUrl { get; set; } = "https://api.iyzipay.com";
    }

    public class PayTROptions
    {
        public string MerchantId { get; set; } = "";
        public string MerchantKey { get; set; } = "";
        public string MerchantSalt { get; set; } = "";
        public string BaseUrl { get; set; } = "https://www.paytr.com";
    }

    public class StripeOptions
    {
        public string SecretKey { get; set; } = "";
        public string PublishableKey { get; set; } = "";
        public string WebhookSecret { get; set; } = "";
        public string BaseUrl { get; set; } = "https://api.stripe.com";
    }
}