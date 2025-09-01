using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace OdemeSistemi.Controllers;
[Authorize]
public class SubscriptionsController : Controller
{
    private readonly ISubscriptionDal _subDal;
    private readonly IMerchantDal _merchantDal;
    private readonly UserManager<ApplicationUser> _users;
    private readonly TenantGuard _guard;

    public SubscriptionsController(ISubscriptionDal subDal, IMerchantDal merchantDal, UserManager<ApplicationUser> users, TenantGuard guard)
    {
        _subDal = subDal; _merchantDal = merchantDal; _users = users; _guard = guard;
    }

    // LISTE: Admin tümünü görür; TenantAdmin sadece kendisini görür
    public async Task<IActionResult> Index()
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        var list = isSysAdmin ? _subDal.GetAll()
                              : (sid.HasValue ? _subDal.GetList(s => s.SubscriptionId == sid.Value) : new List<Subscription>());
        return View(list);
    }

    // DETAY (modal içerik): Admin veya kendi abonesinin TenantAdmin'i
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        var sub = _subDal.GetById(id);
        if (sub is null) return NotFound();

        if (!(isSysAdmin || (isTenantAdmin && sid == id)))
            return Forbid();

        // küçük veri: kullanıcı sayıları / firma sayıları
        var usersCount = sub.Users?.Count ?? 0;      // lazy olabilir; View tarafında gerekirse ayrı çek
        var firmsCount = sub.Merchants?.Count ?? 0;

        ViewBag.CanManage = isSysAdmin || (isTenantAdmin && sid == id);
        return PartialView("_SubscriptionDetailsModal", sub);
    }

    // ADMIN: Yeni abonelik
    [Authorize(Roles = "Admin")]
    [HttpGet] public IActionResult Create() => View(new Subscription { StartAt = DateTime.UtcNow });

    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create(Subscription m)
    {
        if (!ModelState.IsValid) return View(m);
        _subDal.Insert(m);
        TempData["msg"] = "Abonelik oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    // ADMIN veya TenantAdmin (kendi aboneliği): güncelle
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(Subscription m)
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        if (!(isSysAdmin || (isTenantAdmin && sid == m.SubscriptionId))) return Forbid();

        _subDal.Update(m);
        TempData["msg"] = "Abonelik güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // ADMIN veya TenantAdmin(kendi abonesi): kullanıcı oluştur (rol: Merchant/Customer)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(int subscriptionId, string email, string fullName, string role, bool tenantAdmin = false)
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        if (!(isSysAdmin || (isTenantAdmin && sid == subscriptionId))) return Forbid();

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(role))
        {
            TempData["err"] = "Email ve rol zorunlu."; return RedirectToAction(nameof(Index));
        }

        var existing = await _users.FindByEmailAsync(email);
        if (existing != null) { TempData["err"] = "Bu email mevcut."; return RedirectToAction(nameof(Index)); }

        var u = new ApplicationUser
        {
            Email = email,
            UserName = email,
            EmailConfirmed = true,
            FullName = fullName ?? email,
            SubscriptionId = subscriptionId,
            CompanyName = "Bireysel",
            IsCompany = false,
            IsTenantAdmin = tenantAdmin
        };
        var pass = "User123*";
        var cr = await _users.CreateAsync(u, pass);
        if (!cr.Succeeded) { TempData["err"] = string.Join("; ", cr.Errors.Select(e => e.Description)); return RedirectToAction(nameof(Index)); }

        if (role is "Merchant" or "Customer")
            await _users.AddToRoleAsync(u, role);
        else
            await _users.AddToRoleAsync(u, "Customer");

        TempData["msg"] = "Kullanıcı oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    // "Firmalar" butonu -> sadece bu aboneliğin firmaları
    [HttpGet]
    public async Task<IActionResult> Firms(int id)
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        if (!(isSysAdmin || (isTenantAdmin && sid == id))) return Forbid();

        var firms = _merchantDal.GetList(m => m.SubscriptionId == id);
        ViewBag.SubscriptionId = id;
        return View("FirmsOfSubscription", firms);
    }
}