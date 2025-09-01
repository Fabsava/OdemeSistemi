using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface ILedgerService
{
    decimal GetBalance(int merchantId, string currency = "TL");
    List<LedgerEntry> GetLast(int merchantId, int take = 100);

    Task AddPaymentSuccessAsync(Payment payment, CancellationToken ct = default);
    Task<Payout> CreatePayoutAsync(int merchantId, decimal amount, string? iban = null, string currency = "TL", CancellationToken ct = default);
    Task MarkPayoutPaidAsync(int payoutId, string? reference = null, CancellationToken ct = default);
}