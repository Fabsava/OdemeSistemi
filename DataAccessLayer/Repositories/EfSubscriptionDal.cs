using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfSubscriptionDal : GenericRepository<Subscription>, ISubscriptionDal
{
    public EfSubscriptionDal(PaymentContext ctx) : base(ctx) { }
}