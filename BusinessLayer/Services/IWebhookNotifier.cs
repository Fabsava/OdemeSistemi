using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface IWebhookNotifier
{
    Task NotifyPaymentAsync(Payment payment, CancellationToken ct = default);
}