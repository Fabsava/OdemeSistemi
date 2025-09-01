using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfMerchantApiKeyDal : GenericRepository<MerchantApiKey>, IMerchantApiKeyDal
{
    public EfMerchantApiKeyDal(PaymentContext context) : base(context) { }
}