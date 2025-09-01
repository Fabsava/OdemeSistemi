using static BusinessLayer.Models.PaymentDtos;
using static BusinessLayer.Providers.Options;

namespace BusinessLayer.Providers;

public class StripeAdapter : IPaymentProvider
{
    private readonly StripeOptions _opt;
    public PaymentProviderType Type => PaymentProviderType.Stripe;
    public StripeAdapter(StripeOptions opt) => _opt = opt;

    public async Task<PaymentResult> CreatePaymentAsync(PaymentRequest req, CancellationToken ct = default)
        => new PaymentResult { Success = true, Status = "Pending", HtmlFormOrRedirectUrl = "https://checkout.stripe.com/pay/..." };

    public async Task<PaymentResult> CaptureAsync(string providerTransactionId, decimal amount, CancellationToken ct = default)
        => new PaymentResult { Success = true, Status = "Success" };

    public async Task<RefundResult> RefundAsync(RefundRequest req, CancellationToken ct = default)
        => new RefundResult { Success = true };

    public async Task<PaymentResult> CancelAsync(string providerTransactionId, CancellationToken ct = default)
        => new PaymentResult { Success = true, Status = "Canceled" };

    public async Task<VerifyCallbackResult> VerifyCallbackAsync(IDictionary<string, string> formOrHeaders, string? rawBody, CancellationToken ct = default)
        => new VerifyCallbackResult { Verified = true, Status = "Success" };
}