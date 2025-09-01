using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;

namespace BusinessLayer.Manager;

public class TransactionLogManager : ITransactionLogService
{
    private readonly ITransactionLogDal _logDal;

    public TransactionLogManager(ITransactionLogDal logDal)
    {
        _logDal = logDal;
    }

    public void Add(TransactionLog log) => _logDal.Insert(log);
    public void Delete(TransactionLog log) => _logDal.Delete(log);
    public List<TransactionLog> GetLogsByPaymentId(int paymentId) =>
        _logDal.GetList(x => x.PaymentId == paymentId);
}