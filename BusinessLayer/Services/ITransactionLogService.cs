using EntityLayer.Entity;

namespace BusinessLayer.Services;

public interface ITransactionLogService
{
    void Add(TransactionLog log);
    void Delete(TransactionLog log);
    List<TransactionLog> GetLogsByPaymentId(int paymentId);
}