using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfInstallmentPaymentDal : GenericRepository<InstallmentPayment>, IInstallmentPaymentDal
{ public EfInstallmentPaymentDal(PaymentContext c) : base(c) { } }