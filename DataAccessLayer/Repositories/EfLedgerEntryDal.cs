using DataAccessLayer.Abstract;
using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;
using Microsoft.EntityFrameworkCore;

namespace DataAccessLayer.Repositories;

public class EfLedgerEntryDal : GenericRepository<LedgerEntry>, ILedgerEntryDal
{
    private readonly PaymentContext _ctx;
    public EfLedgerEntryDal(PaymentContext ctx) : base(ctx) { _ctx = ctx; }

    public decimal GetBalance(int merchantId, string currency = "TL")
    {
        // Side: Credit=+1, Debit=-1
        var q = _ctx.LedgerEntries.Where(x => x.MerchantId == merchantId && x.Currency == currency);
        var sum = q.AsNoTracking().Select(x => (decimal)x.Side * x.Amount).Sum();
        return sum;
    }

    public List<LedgerEntry> GetLast(int merchantId, int take = 100)
    {
        return _ctx.LedgerEntries
            .AsNoTracking()
            .Where(x => x.MerchantId == merchantId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(take)
            .ToList();
    }
}