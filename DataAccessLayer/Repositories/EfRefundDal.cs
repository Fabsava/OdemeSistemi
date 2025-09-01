using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfRefundDal : GenericRepository<Refund>, IRefundDal
{
    public EfRefundDal(PaymentContext context) : base(context) { }
}