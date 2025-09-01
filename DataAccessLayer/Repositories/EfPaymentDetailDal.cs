using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfPaymentDetailDal : GenericRepository<PaymentDetail>, IPaymentDetailDal
{
    public EfPaymentDetailDal(PaymentContext context) : base(context) { }
}