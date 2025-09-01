using EntityLayer.Entity;

namespace DataAccessLayer.Abstract;

public interface ILedgerEntryDal : IGenericDal<LedgerEntry>
{
    decimal GetBalance(int merchantId, string currency = "TL"); // Credit - Debit
    List<LedgerEntry> GetLast(int merchantId, int take = 100);
}