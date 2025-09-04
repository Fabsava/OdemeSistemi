using EntityLayer.Entity;

namespace DataAccessLayer.Abstract;

public interface IMonthlyStatementLineDal : IGenericDal<MonthlyStatementLine>
{
    List<MonthlyStatementLine> GetByStatementId(int statementId);
}