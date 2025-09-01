using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;

namespace BusinessLayer.Manager;

public class LedgerManager: ILedgerService
{
    private readonly ILedgerEntryDal _ledgerDal;
    private readonly IPayoutDal _payoutDal;
    private readonly IMerchantDal _merchantDal;

    public LedgerManager(ILedgerEntryDal ledgerDal, IPayoutDal payoutDal, IMerchantDal merchantDal)
    {
        _ledgerDal = ledgerDal; _payoutDal = payoutDal; _merchantDal = merchantDal;
    }

    public decimal GetBalance(int merchantId, string currency = "TL") => _ledgerDal.GetBalance(merchantId, currency);
    public List<LedgerEntry> GetLast(int merchantId, int take = 100) => _ledgerDal.GetLast(merchantId, take);

    public async Task AddPaymentSuccessAsync(Payment payment, CancellationToken ct = default)
    {
        var m = _merchantDal.GetById(payment.MerchantId) ?? throw new Exception("Merchant not found");
        var commission = Math.Max(0m, Math.Round(payment.Amount * m.FeeRatePercent / 100m, 2) + m.FixedFee);
        var net = Math.Max(0m, Math.Round(payment.Amount - commission, 2));

        _ledgerDal.Insert(new LedgerEntry
        {
            MerchantId = payment.MerchantId,
            PaymentId = payment.PaymentId,
            Amount = net,
            Currency = payment.Currency,
            Side = LedgerSide.Credit,
            Account = "Settlement",
            Description = $"Payment #{payment.PaymentId} net ({payment.Amount:0.00}-{commission:0.00})"
        });

        await Task.CompletedTask;
    }

    public async Task<Payout> CreatePayoutAsync(int merchantId, decimal amount, string? iban = null, string currency = "TL", CancellationToken ct = default)
    {
        var bal = GetBalance(merchantId, currency);
        if (amount <= 0m) throw new InvalidOperationException("Tutar > 0 olmalı.");
        if (amount > bal) throw new InvalidOperationException("Bakiye yetersiz.");

        var m = _merchantDal.GetById(merchantId) ?? throw new Exception("Merchant not found");
        var targetIban = string.IsNullOrWhiteSpace(iban) ? (m.SettlementIban ?? "") : iban;
        if (string.IsNullOrWhiteSpace(targetIban)) throw new InvalidOperationException("IBAN eksik.");

        var p = new Payout
        {
            MerchantId = merchantId,
            Amount = amount,
            Currency = currency,
            Iban = targetIban,
            Status = "Scheduled",
            ScheduledAt = DateTime.UtcNow
        };
        _payoutDal.Insert(p);

        // Ledger'da düş (bakiyeyi azalt)
        _ledgerDal.Insert(new LedgerEntry
        {
            MerchantId = merchantId,
            PayoutId = p.PayoutId,
            Amount = amount,
            Currency = currency,
            Side = LedgerSide.Debit,
            Account = "Settlement",
            Description = $"Payout #{p.PayoutId} scheduled to {targetIban}"
        });

        return await Task.FromResult(p);
    }

    public async Task MarkPayoutPaidAsync(int payoutId, string? reference = null, CancellationToken ct = default)
    {
        var p = _payoutDal.GetById(payoutId) ?? throw new Exception("Payout not found");
        if (p.Status == "Paid") return;
        p.Status = "Paid";
        p.PaidAt = DateTime.UtcNow;
        p.Reference = reference;
        _payoutDal.Update(p);
        await Task.CompletedTask;
    }
}