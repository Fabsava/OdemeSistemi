using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;
using Microsoft.EntityFrameworkCore;

namespace DataAccessLayer.Repositories;

public class EfMonthlyStatementDal : GenericRepository<MonthlyStatement>, IMonthlyStatementDal
{
    private readonly PaymentContext _context;
    public EfMonthlyStatementDal(PaymentContext context) : base(context)
    {
        _context = context;
    }

    public MonthlyStatement? GetByKey(int merchantId, int userId, int year, int month)
    {
        return _context.Set<MonthlyStatement>()
            .AsNoTracking()
            .FirstOrDefault(x =>
                x.MerchantId == merchantId &&
                x.UserId == userId &&
                x.Year == year &&
                x.Month == month);
    }
}