using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfMerchantDal : GenericRepository<Merchant>, IMerchantDal
{
    public EfMerchantDal(PaymentContext context) : base(context) { }
}