using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfPayoutDal : GenericRepository<Payout>, IPayoutDal
{
    public EfPayoutDal(PaymentContext ctx) : base(ctx) { }
}