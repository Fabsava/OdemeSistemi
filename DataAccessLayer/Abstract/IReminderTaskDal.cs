using EntityLayer.Entity;

namespace DataAccessLayer.Abstract;

public interface IReminderTaskDal : IGenericDal<ReminderTask>
{
    List<ReminderTask> GetDue(DateTime now, int take);
    List<ReminderTask> GetPlannedForInvoice(int invoiceId);
    void BulkInsert(IEnumerable<ReminderTask> tasks);
    void BulkUpdate(IEnumerable<ReminderTask> tasks);
}