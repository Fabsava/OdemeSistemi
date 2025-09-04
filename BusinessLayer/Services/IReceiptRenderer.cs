using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface IReceiptRenderer
{
    byte[] RenderPaymentReceipt(Payment payment, Merchant merchant, ApplicationUser user,
        Invoice? invoice, IEnumerable<InvoiceItem>? items);

    byte[] RenderMonthlyStatement(MonthlyStatement st, Merchant merchant, ApplicationUser? user, IEnumerable<MonthlyStatementLine> lines);
}