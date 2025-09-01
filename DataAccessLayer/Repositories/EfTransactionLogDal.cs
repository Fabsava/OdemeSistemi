using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfTransactionLogDal : GenericRepository<TransactionLog>, ITransactionLogDal
{
    public EfTransactionLogDal(PaymentContext context) : base(context) { }
}