using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfUserDal : GenericRepository<ApplicationUser>, IUserDal
{
    public EfUserDal(PaymentContext context) : base(context) { }
}