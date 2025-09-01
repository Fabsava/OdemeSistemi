using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfInvoiceItemDal : GenericRepository<InvoiceItem>, IInvoiceItemDal
{
    public EfInvoiceItemDal(PaymentContext context) : base(context) { }
}