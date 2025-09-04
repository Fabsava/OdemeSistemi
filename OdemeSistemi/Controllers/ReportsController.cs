using DataAccessLayer.Concrete.Context;
using EntityLayer.Entity;
using Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace OdemeSistemi.Controllers;
[Authorize]
public class ReportsController : Controller
{
    private readonly PaymentContext _ctx;
    private readonly TenantGuard _guard;
    private readonly UserManager<ApplicationUser> _users;

    public ReportsController(PaymentContext ctx, TenantGuard guard, UserManager<ApplicationUser> users)
    {
        _ctx = ctx; _guard = guard; _users = users;
    }

    // Filtre/ekran
    [HttpGet]
    public async Task<IActionResult> Index(int? merchantId, DateTime? from, DateTime? to)
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        if (!sid.HasValue) return Forbid(); // tenantsız kullanıcı yok say

        // Bu kullanıcının erişebildiği merchant'lar (kendi subscription'ı)
        var merchantList = await _ctx.Merchants
            .Where(m => m.SubscriptionId == sid.Value)
            .OrderBy(m => m.MerchantName)
            .Select(m => new { m.MerchantId, m.MerchantName })
            .ToListAsync();

        ViewBag.Merchants = merchantList;
        ViewBag.SelectedMerchantId = merchantId ?? 0;
        ViewBag.From = (from ?? DateTime.UtcNow.AddDays(-30)).ToLocalTime();
        ViewBag.To = (to ?? DateTime.UtcNow).ToLocalTime();

        return View();
    }

    // Tek endpoint: Kartlar + Tüm grafik datasetleri JSON döner
    [HttpGet]
    public async Task<IActionResult> Data(DateTime? from, DateTime? to, int? merchantId)
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        if (!sid.HasValue) return Forbid();

        var startUtc = (from ?? DateTime.UtcNow.AddDays(-30)).ToUniversalTime();
        var endUtc = (to ?? DateTime.UtcNow).ToUniversalTime();

        // Merchant filtresi: sadece kendi aboneliğine ait ise geçerli
        int? mid = null;
        if (merchantId.HasValue && merchantId.Value > 0)
        {
            var belongs = await _ctx.Merchants.AnyAsync(m =>
                m.MerchantId == merchantId.Value && m.SubscriptionId == sid.Value);
            if (belongs) mid = merchantId.Value;
        }

        // Ödemeler (tenant + tarih + (opsiyonel) merchant)
        var payQ = _ctx.Payments
            .AsNoTracking()
            .Where(p => p.Merchant.SubscriptionId == sid.Value)
            .Where(p => (p.CompletedAt ?? p.CreatedAt) >= startUtc && (p.CompletedAt ?? p.CreatedAt) <= endUtc);

        if (mid.HasValue)
            payQ = payQ.Where(p => p.MerchantId == mid.Value);

        // Başarılı/başarısız
        var successQ = payQ.Where(p => p.Status == "Success");
        var failedQ = payQ.Where(p => p.Status == "Failed" || p.Status == "Canceled");

        var gross = await successQ.SumAsync(p => (decimal?)p.Amount) ?? 0m;
        var successCount = await successQ.CountAsync();
        var failCount = await failedQ.CountAsync();
        var attempts = successCount + failCount;
        var avgTicket = successCount > 0 ? (double)gross / successCount : 0.0;

        // Benzersiz ödeyen sayısı
        var uniquePayerCount = await successQ.Select(p => p.UserId).Distinct().CountAsync();

        // Ücretler: merchant fee + fixed fee (net gelir)
        var feeRows = await successQ
            .Select(p => new {
                p.Amount,
                p.Merchant.FeeRatePercent,
                p.Merchant.FixedFee
            }).ToListAsync();

        decimal totalFee = 0m;
        foreach (var r in feeRows)
        {
            var fee = (r.Amount * (r.FeeRatePercent / 100m)) + r.FixedFee;
            totalFee += fee;
        }
        var net = gross - totalFee;

        // Günlük seri
        var daily = await successQ
            .GroupBy(p => (p.CompletedAt ?? p.CreatedAt).Date)
            .Select(g => new { d = g.Key, sum = g.Sum(x => x.Amount) })
            .OrderBy(x => x.d)
            .ToListAsync();

        // Firma kırılımı
        var byMerchant = await successQ
            .GroupBy(p => new { p.MerchantId, p.Merchant.MerchantName })
            .Select(g => new { g.Key.MerchantId, g.Key.MerchantName, sum = g.Sum(x => x.Amount) })
            .OrderByDescending(x => x.sum)
            .ToListAsync();

        // Top müşteriler
        var topCustomers = await successQ
            .GroupBy(p => p.UserId)
            .Select(g => new { UserId = g.Key, Sum = g.Sum(x => x.Amount) })
            .OrderByDescending(x => x.Sum).Take(10)
            .Join(_ctx.Users, g => g.UserId, u => u.Id, (g, u) => new { u.Email, u.FullName, g.Sum })
            .ToListAsync();

        // Vadesi gelen/gelenek faturalar (ödenmemiş)
        var invQ = _ctx.Invoices.AsNoTracking()
            .Where(i => i.Merchant.SubscriptionId == sid.Value)
            .Where(i => i.Status != "Paid");

        if (mid.HasValue)
            invQ = invQ.Where(i => i.MerchantId == mid.Value);

        var now = DateTime.UtcNow;
        var invoicesOutstanding = await invQ.SumAsync(i => (decimal?)i.Total) ?? 0m;

        int Age(DateTime createdUtc) => (int)(now - createdUtc).TotalDays;
        var agingRows = await invQ.Select(i => new { i.Total, i.CreatedAt }).ToListAsync();
        decimal b0_30 = 0, b31_60 = 0, b61_90 = 0, b90p = 0;
        foreach (var r in agingRows)
        {
            var days = Age(r.CreatedAt.ToUniversalTime());
            if (days <= 30) b0_30 += r.Total;
            else if (days <= 60) b31_60 += r.Total;
            else if (days <= 90) b61_90 += r.Total;
            else b90p += r.Total;
        }

        var data = new
        {
            kpis = new
            {
                gross = Math.Round(gross, 2),
                net = Math.Round(net, 2),
                fee = Math.Round(totalFee, 2),
                successCount,
                failCount,
                attempts,
                conversion = attempts > 0 ? Math.Round(100.0 * successCount / attempts, 2) : 0.0,
                avgTicket = Math.Round(avgTicket, 2),
                uniquePayers = uniquePayerCount,
                invoicesOutstanding = Math.Round(invoicesOutstanding, 2)
            },
            daily = daily.Select(x => new { date = x.d.ToString("yyyy-MM-dd"), sum = Math.Round(x.sum, 2) }),
            byMerchant = byMerchant.Select(x => new { x.MerchantId, x.MerchantName, sum = Math.Round(x.sum, 2) }),
            topCustomers = topCustomers.Select(x => new { name = string.IsNullOrWhiteSpace(x.FullName) ? x.Email : x.FullName, sum = Math.Round(x.Sum, 2) }),
            aging = new
            {
                b0_30 = Math.Round(b0_30, 2),
                b31_60 = Math.Round(b31_60, 2),
                b61_90 = Math.Round(b61_90, 2),
                b90p = Math.Round(b90p, 2)
            }
        };

        return Json(data);
    }
}