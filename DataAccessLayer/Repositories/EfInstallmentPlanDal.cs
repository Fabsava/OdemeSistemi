using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;

namespace DataAccessLayer.Repositories;

public class EfInstallmentPlanDal : GenericRepository<InstallmentPlan>, IInstallmentPlanDal
{ public EfInstallmentPlanDal(PaymentContext c) : base(c) { } }