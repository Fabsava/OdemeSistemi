using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfPaymentDal : GenericRepository<Payment>, IPaymentDal
{
    public EfPaymentDal(PaymentContext context) : base(context) { }
}