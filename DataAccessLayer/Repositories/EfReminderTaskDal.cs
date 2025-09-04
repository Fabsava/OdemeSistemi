using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;
using Microsoft.EntityFrameworkCore;

namespace DataAccessLayer.Repositories;

public class EfReminderTaskDal : GenericRepository<ReminderTask>, IReminderTaskDal
{
    private readonly PaymentContext _context;
    public EfReminderTaskDal(PaymentContext context) : base(context)
    {
        _context = context;
    }

    public List<ReminderTask> GetDue(DateTime now, int take)
    {
        return _context.Set<ReminderTask>()
            .Where(x => x.Status == "Planned" && x.PlannedAt <= now)
            .OrderBy(x => x.PlannedAt)
            .Take(take)
            .AsNoTracking()
        .ToList();
    }

    public List<ReminderTask> GetPlannedForInvoice(int invoiceId)
    {
        return _context.Set<ReminderTask>()
            .Where(x => x.InvoiceId == invoiceId && x.Status == "Planned")
            .AsNoTracking().ToList();
    }

    public void BulkInsert(IEnumerable<ReminderTask> tasks)
    {
        _context.AddRange(tasks);
        _context.SaveChanges();
    }

    public void BulkUpdate(IEnumerable<ReminderTask> tasks)
    {
        _context.UpdateRange(tasks);
        _context.SaveChanges();
    }
}