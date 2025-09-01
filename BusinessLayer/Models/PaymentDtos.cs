namespace BusinessLayer.Models;

public class PaymentDtos
{
    public enum PaymentProviderType
    {
        Iyzico = 1,
        PayTR = 2,
        Stripe = 3
    }

    public record PaymentRequest
    {
        public int PaymentId { get; init; }          // Bizim Payment PK
        public decimal Amount { get; init; }
        public string Currency { get; init; } = "TRY";
        public string? ConversationId { get; init; }  // idempotency / uyum
        public string? ReturnUrl { get; init; }       // 3D Secure / redirect için
        public string? CallbackUrl { get; init; }     // webhook/callback
                                                      // Kartlı akış için (token-first önerilir; burada bUse3DSecure asit tuttuk)
        public string? CardHolderName { get; init; }
        public string? CardNumber { get; init; }      // PROD’da token kullan!
        public string? ExpiryMonth { get; init; }
        public string? ExpiryYear { get; init; }
        public string? Cvv { get; init; }
        public bool Use3DSecure { get; init; } = true;
        public string CustomerEmail { get; init; } = "";
        public string CustomerIp { get; init; } = "";
        public List<BasketItem> Basket { get; init; } = new();
    }

    public record PaymentResult
    {
        public bool Success { get; init; }
        public string Status { get; init; } = "Pending"; // Success/Failed/Pending
        public string? ProviderTransactionId { get; init; } // bank/prov referans
        public string? HtmlFormOrRedirectUrl { get; init; } // 3DS: POST formu vs.
        public string? ErrorCode { get; init; }
        public string? ErrorMessage { get; init; }
        public string? RawResponse { get; init; } // debug/log amaçlı
    }

    public record RefundRequest
    {
        public int PaymentId { get; init; }         // bizdeki payment
        public string ProviderTransactionId { get; init; } // sağlayıcı referansı
        public decimal Amount { get; init; }
        public string Currency { get; init; } = "TRY";
    }

    public record RefundResult
    {
        public bool Success { get; init; }
        public string? ErrorCode { get; init; }
        public string? ErrorMessage { get; init; }
        public string? RawResponse { get; init; }
    }

    public record VerifyCallbackResult
    {
        public bool Verified { get; init; }
        public string Status { get; init; } = "Pending"; // Success/Failed/Pending
        public string? ProviderTransactionId { get; init; }
        public string? ErrorMessage { get; init; }
    }
}