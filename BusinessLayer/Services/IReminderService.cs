using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface IReminderService
{
    Task EnsureScheduledForInvoiceAsync(Invoice inv, CancellationToken ct = default);

    Task CancelForInvoicesAsync(IEnumerable<int> invoiceIds, string reason, CancellationToken ct = default);

    Task<int> ProcessDueAsync(DateTime now, CancellationToken ct = default);

    Task<int> EnsureScheduledForOpenInvoicesAsync(CancellationToken ct = default);
}