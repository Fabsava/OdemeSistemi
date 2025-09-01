using static BusinessLayer.Models.PaymentDtos;
using static BusinessLayer.Providers.Options;

namespace BusinessLayer.Providers;

public class IyzicoAdapter : IPaymentProvider
{
    private readonly IyzicoOptions _opt;
    public PaymentProviderType Type => PaymentProviderType.Iyzico;

    public IyzicoAdapter(IyzicoOptions opt) => _opt = opt;

    public async Task<PaymentResult> CreatePaymentAsync(PaymentRequest req, CancellationToken ct = default)
    {
        // TODO: Iyzipay SDK/HTTP ile ödeme başlat.
        // 3D ise: Html formu (auto-submit) veya redirect url dönebilirsin.
        return new PaymentResult { Success = true, Status = "Pending", HtmlFormOrRedirectUrl = "<form ...>...</form>", RawResponse = "{}" };
    }

    public async Task<PaymentResult> CaptureAsync(string providerTransactionId, decimal amount, CancellationToken ct = default)
        => new PaymentResult { Success = true, Status = "Success", ProviderTransactionId = providerTransactionId };

    public async Task<RefundResult> RefundAsync(RefundRequest req, CancellationToken ct = default)
        => new RefundResult { Success = true, RawResponse = "{}" };

    public async Task<PaymentResult> CancelAsync(string providerTransactionId, CancellationToken ct = default)
        => new PaymentResult { Success = true, Status = "Canceled", ProviderTransactionId = providerTransactionId };

    public async Task<VerifyCallbackResult> VerifyCallbackAsync(
        IDictionary<string, string> formOrHeaders, string? rawBody, CancellationToken ct = default)
    {
        formOrHeaders.TryGetValue("paymentId", out var paymentId);

        return new VerifyCallbackResult
        {
            Verified = true,
            Status = "Success",
            ProviderTransactionId = paymentId // yoksa null döner
        };
    }

}