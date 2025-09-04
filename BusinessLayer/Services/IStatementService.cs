using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface IStatementService
{
    Task<MonthlyStatement> GenerateAsync(int merchantId, int userId, int year, int month, CancellationToken ct = default);

    Task<(Payment payment, PaymentLink link)> CreatePaymentAndLinkAsync(
        int statementId, string? description, CancellationToken ct = default);

    Task MarkPaidAsync(int statementId, int paymentId, DateTime paidAt, CancellationToken ct = default);

    MonthlyStatement GetById(int id);
    List<MonthlyStatementLine> GetLines(int id);
    byte[] RenderPdf(int id);
}