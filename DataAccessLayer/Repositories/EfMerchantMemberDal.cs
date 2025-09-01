using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfMerchantMemberDal : GenericRepository<MerchantMember>, IMerchantMemberDal
{
    public EfMerchantMemberDal(PaymentContext context) : base(context) { }
}