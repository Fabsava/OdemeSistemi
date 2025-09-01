using static BusinessLayer.Models.PaymentDtos;

namespace BusinessLayer.Providers;

public class FakePayTRAdapter : IPaymentProvider
{
    public PaymentProviderType Type => PaymentProviderType.PayTR;

    public Task<PaymentResult> CreatePaymentAsync(PaymentRequest req, CancellationToken ct = default)
    {
        var token = Guid.NewGuid().ToString("N");
        var url = $"/fake/paytr/checkout?paymentId={req.PaymentId}&token={token}";

        return Task.FromResult(new PaymentResult
        {
            Success = true,
            Status = "Pending",
            HtmlFormOrRedirectUrl = url,
            RawResponse = "{\"fake\":true}"
        });
    }

    public Task<PaymentResult> CaptureAsync(string providerTransactionId, decimal amount, CancellationToken ct = default)
        => Task.FromResult(new PaymentResult { Success = true, Status = "Success", ProviderTransactionId = providerTransactionId });

    public Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default)
        => Task.FromResult(new RefundResult { Success = true });

    public Task<PaymentResult> CancelAsync(string providerTransactionId, CancellationToken ct = default)
        => Task.FromResult(new PaymentResult { Success = true, Status = "Canceled" });

    public Task<VerifyCallbackResult> VerifyCallbackAsync(IDictionary<string, string> form, string? rawBody, CancellationToken ct = default)
    {
        form.TryGetValue("merchant_oid", out var oid);
        form.TryGetValue("status", out var status);
        var final = (status ?? "").Equals("success", StringComparison.OrdinalIgnoreCase) ? "Success" : "Failed";

        return Task.FromResult(new VerifyCallbackResult
        {
            Verified = true,                    // FAKE: her zaman geçerli say
            Status = final,
            ProviderTransactionId = oid
        });
    }
}