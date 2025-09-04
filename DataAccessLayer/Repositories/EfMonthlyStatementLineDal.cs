using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;
using Microsoft.EntityFrameworkCore;

namespace DataAccessLayer.Repositories;

public class EfMonthlyStatementLineDal : GenericRepository<MonthlyStatementLine>, IMonthlyStatementLineDal
{
    private readonly PaymentContext _context;
    public EfMonthlyStatementLineDal(PaymentContext context) : base(context)
    {
        _context = context;
    }

    public List<MonthlyStatementLine> GetByStatementId(int statementId)
    {
        return _context.Set<MonthlyStatementLine>()
            .AsNoTracking()
            .Where(x => x.MonthlyStatementId == statementId)
            .OrderBy(x => x.InvoiceDate)
            .ToList();
    }
}