using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface IInstallmentService
{
    (decimal monthly, List<InstallmentItem> schedule) PreviewEqualPlan(
        decimal principal, int count, decimal monthlyRate, int deferMonths = 0, decimal feePerInstallment = 0m, DateTime? firstDue = null);

    // Planı oluşturur + kalemleri yazar
    InstallmentPlan CreateEqualPlan(int invoiceId, int count, decimal monthlyRate,
        int deferMonths = 0, decimal feePerInstallment = 0m, DateTime? firstDue = null,
        decimal upfrontDiscountPercent = 0m, DateTime? upfrontUntil = null);

    // Ödeme uygula (kısmi ödeme dahil) – faiz→ücret→anapara sırası, en eski taksitten
    Task ApplyPaymentAsync(int planId, int paymentId, decimal amount, DateTime when, CancellationToken ct = default);

    // Erken kapama için tutar: gecikmiş + bugüne kadar tahakkuk eden faiz + kalan anapara (gelecek faizler sıfır)
    Task<decimal> GetEarlyPayoffAmountAsync(int planId, DateTime when, CancellationToken ct = default);

    decimal GetRemainingAmount(int planId);
}