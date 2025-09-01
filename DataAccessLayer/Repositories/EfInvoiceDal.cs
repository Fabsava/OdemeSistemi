using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfInvoiceDal : GenericRepository<Invoice>, IInvoiceDal
{
    public EfInvoiceDal(PaymentContext context) : base(context) { }
}