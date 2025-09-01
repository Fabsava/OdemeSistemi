using static BusinessLayer.Models.PaymentDtos;

namespace BusinessLayer.Providers;

public interface IPaymentProvider
{
    PaymentProviderType Type { get; }
    Task<PaymentResult> CreatePaymentAsync(PaymentRequest request, CancellationToken ct = default);
    Task<PaymentResult> CaptureAsync(string providerTransactionId, decimal amount, CancellationToken ct = default); // opsiyonel
    Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default);
    Task<PaymentResult> CancelAsync(string providerTransactionId, CancellationToken ct = default);
    Task<VerifyCallbackResult> VerifyCallbackAsync(IDictionary<string, string> formOrHeaders, string? rawBody, CancellationToken ct = default);
}