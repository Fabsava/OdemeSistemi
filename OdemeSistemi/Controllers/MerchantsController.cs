using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Security.Cryptography;

namespace OdemeSistemi.Controllers;
[Authorize(Roles = "Admin,Merchant")]
public class MerchantsController : Controller
{
    private readonly IMerchantDal _merchantDal;
    private readonly ISubscriptionDal _subDal;
    private readonly TenantGuard _guard;

    public MerchantsController(IMerchantDal merchantDal, ISubscriptionDal subDal, TenantGuard guard)
    {
        _merchantDal = merchantDal; _subDal = subDal; _guard = guard;
    }

    private IActionResult NotYourTenant(int? mySid, int targetSid)
    {
        TempData["err"] = $"Bu firma sizin aboneliğinize ait değil (Sizin: #{(mySid?.ToString() ?? "-")}, Firma: #{targetSid}).";
        return RedirectToAction(nameof(Index));
    }

    private static bool IsMyTenant(int? mySid, int targetSid)
        => mySid.HasValue && mySid.Value == targetSid;

    public async Task<IActionResult> Index()
    {
        var (me, sid, _isSysAdmin, _isTenantAdmin) = await _guard.WhoAmI(User);

        var all = _merchantDal.GetAll().OrderBy(x => x.MerchantId).ToList();
        ViewBag.MySid = sid;                
        ViewBag.CanManage = true;            
        ViewBag.IsSysAdmin = false;         
        return View(all);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var (me, sid, _isSysAdmin, _isTenantAdmin) = await _guard.WhoAmI(User);
        if (!sid.HasValue) return Forbid();

        var sub = _subDal.GetById(sid.Value);
        ViewBag.MySid = sid.Value;
        ViewBag.SubName = sub?.Name;

        return View(new Merchant
        {
            IsActive = true,
            FeeRatePercent = 2.90m,
            FixedFee = 0.49m
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Merchant m)
    {
        var (me, sid, _isSysAdmin, _isTenantAdmin) = await _guard.WhoAmI(User);
        if (!sid.HasValue) return Forbid();

        m.SubscriptionId = sid.Value;

        if (string.IsNullOrWhiteSpace(m.ApiKey))
            m.ApiKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));

        if (m.ProviderType == 0)
            m.ProviderType = (int)BusinessLayer.Models.PaymentDtos.PaymentProviderType.PayTR;

        m.CallbackUrl ??= "/payments/callback/paytr";
        m.OkUrl ??= "/Payments/Result";
        m.FailUrl ??= "/Payments/Result";
        m.CreatedAt = DateTime.Now;

        // Limit kontrolü
        var sub = _subDal.GetById(m.SubscriptionId);
        var firmCount = _merchantDal.GetList(x => x.SubscriptionId == m.SubscriptionId).Count;
        if (sub != null && firmCount >= sub.MaxMerchants)
        {
            ModelState.AddModelError("", $"Firma limiti aşıldı (Max: {sub.MaxMerchants}).");
            return View(m);
        }

        _merchantDal.Insert(m);
        TempData["msg"] = "Firma oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var (me, sid, _isSysAdmin, _isTenantAdmin) = await _guard.WhoAmI(User);
        var m = _merchantDal.GetById(id);
        if (m is null) return NotFound();

        if (!IsMyTenant(sid, m.SubscriptionId))
            return NotYourTenant(sid, m.SubscriptionId);

        // Sadece isim gösterelim
        var sub = _subDal.GetById(m.SubscriptionId);
        ViewBag.SubNameOnly = sub?.Name ?? "Abonelik";

        return View(m);
    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Merchant input)
    {
        var (me, sid, _isSysAdmin, _isTenantAdmin) = await _guard.WhoAmI(User);
        var cur = _merchantDal.GetById(input.MerchantId);
        if (cur is null) return NotFound();

        if (!IsMyTenant(sid, cur.SubscriptionId))
            return NotYourTenant(sid, cur.SubscriptionId);

        cur.MerchantName = input.MerchantName;
        cur.NotificationEmail = input.NotificationEmail;
        cur.SettlementIban = input.SettlementIban;
        cur.FeeRatePercent = input.FeeRatePercent;
        cur.FixedFee = input.FixedFee;
        cur.IsActive = input.IsActive;

        if (!string.IsNullOrWhiteSpace(input.CallbackUrl)) cur.CallbackUrl = input.CallbackUrl;
        if (!string.IsNullOrWhiteSpace(input.OkUrl)) cur.OkUrl = input.OkUrl;
        if (!string.IsNullOrWhiteSpace(input.FailUrl)) cur.FailUrl = input.FailUrl;
        if (input.ProviderType != 0) cur.ProviderType = input.ProviderType;

        _merchantDal.Update(cur);
        TempData["msg"] = "Firma güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    private static string GenerateApiKey(int bytes = 24)
    {
        var b = new byte[bytes];
        System.Security.Cryptography.RandomNumberGenerator.Fill(b);
        return Convert.ToHexString(b);
    }
}