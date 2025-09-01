using BusinessLayer.Models;
using EntityLayer.Entity;
using static BusinessLayer.Models.PaymentDtos;

namespace BusinessLayer.Services;

public interface IPaymentService
{
    void Add(Payment payment);
    void Update(Payment payment);
    void Delete(Payment payment);
    Payment GetById(int id);
    List<Payment> GetAll();


    Task<PaymentResult> StartAsync(int paymentId, CancellationToken ct = default);

    Task<RefundResult> RefundAsync(int paymentId, decimal amount, CancellationToken ct = default);
    Task<PaymentResult> CancelAsync(int paymentId, CancellationToken ct = default);

    // Uzun overload (gerçek parametrelerle)
    Task<PaymentResult> StartAsync(int paymentId, string customerIp, string customerEmail, List<BasketItem> basket, CancellationToken ct = default);
    Task<VerifyCallbackResult> VerifyAsync(int paymentId, IDictionary<string, string> form, string? rawBody, CancellationToken ct = default);
}