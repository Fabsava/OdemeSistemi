using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfInstallmentItemDal : GenericRepository<InstallmentItem>, IInstallmentItemDal
{ public EfInstallmentItemDal(PaymentContext c) : base(c) { } }