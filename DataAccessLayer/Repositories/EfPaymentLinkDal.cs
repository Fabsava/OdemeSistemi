using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfPaymentLinkDal : GenericRepository<PaymentLink>, IPaymentLinkDal
{
    public EfPaymentLinkDal(PaymentContext context) : base(context) { }
}