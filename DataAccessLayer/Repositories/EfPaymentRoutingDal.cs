using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfPaymentRoutingDal : GenericRepository<PaymentRouting>, IPaymentRoutingDal
{ public EfPaymentRoutingDal(PaymentContext c) : base(c) { } }