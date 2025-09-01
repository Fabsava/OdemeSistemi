using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace OdemeSistemi.Controllers;
[Authorize(Roles = "Admin,Merchant")]
public class MerchantBalanceController : Controller
{
    private readonly ILedgerService _ledger;
    private readonly IMerchantDal _merchantDal;
    private readonly IMerchantMemberDal _memberDal;
    private readonly UserManager<ApplicationUser> _userManager;

    public MerchantBalanceController(ILedgerService ledger, IMerchantDal merchantDal, IMerchantMemberDal memberDal, UserManager<ApplicationUser> userManager)
    {
        _ledger = ledger; _merchantDal = merchantDal; _memberDal = memberDal; _userManager = userManager;
    }

    private async Task<Merchant?> ResolveMyMerchantAsync(int? merchantId)
    {
        var me = await _userManager.GetUserAsync(User);
        var isAdmin = me != null && await _userManager.IsInRoleAsync(me, "Admin");
        if (isAdmin) return merchantId.HasValue ? _merchantDal.GetById(merchantId.Value) : _merchantDal.GetAll().FirstOrDefault();

        var myIds = _memberDal.GetList(x => x.UserId == me!.Id && x.IsActive).Select(x => x.MerchantId).ToList();
        if (!myIds.Any()) return null;
        return merchantId.HasValue ? _merchantDal.GetById(merchantId.Value) : _merchantDal.GetById(myIds.First());
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? merchantId)
    {
        var m = await ResolveMyMerchantAsync(merchantId);
        if (m is null) return Content("Firma erişimi yok.");

        var bal = _ledger.GetBalance(m.MerchantId, "TL");
        var rows = _ledger.GetLast(m.MerchantId, 100);
        ViewBag.Merchant = m;
        ViewBag.Balance = bal;
        return View(rows);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Payout(int merchantId, decimal amount, string? iban)
    {
        var m = await ResolveMyMerchantAsync(merchantId);
        if (m is null || m.MerchantId != merchantId) return Forbid();

        try
        {
            var p = await _ledger.CreatePayoutAsync(merchantId, amount, iban);
            TempData["msg"] = $"Payout #{p.PayoutId} planlandı.";
        }
        catch (Exception ex)
        {
            TempData["err"] = ex.Message;
        }
        return RedirectToAction(nameof(Index), new { merchantId });
    }

    // (opsiyonel) admin için ödeme tamamlandı işaretleme
    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPaid(int payoutId, string? reference, int merchantId)
    {
        await _ledger.MarkPayoutPaidAsync(payoutId, reference);
        TempData["msg"] = $"Payout #{payoutId} paid.";
        return RedirectToAction(nameof(Index), new { merchantId });
    }
}