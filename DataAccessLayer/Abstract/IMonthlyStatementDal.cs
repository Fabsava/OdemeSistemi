using EntityLayer.Entity;

namespace DataAccessLayer.Abstract;

public interface IMonthlyStatementDal : IGenericDal<MonthlyStatement>
{
    MonthlyStatement? GetByKey(int merchantId, int userId, int year, int month);
}