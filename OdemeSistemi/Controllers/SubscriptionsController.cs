using BusinessLayer.Manager;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace OdemeSistemi.Controllers;
[Authorize]
public class SubscriptionsController : Controller
{
    private readonly ISubscriptionDal _subDal;
    private readonly IMerchantDal _merchantDal;
    private readonly UserManager<ApplicationUser> _users;
    private readonly TenantGuard _guard;
    private readonly UserManager<ApplicationUser> _userManager;

    public SubscriptionsController(ISubscriptionDal subDal, IMerchantDal merchantDal, UserManager<ApplicationUser> users, TenantGuard guard, UserManager<ApplicationUser> userManager)
    {
        _subDal = subDal; _merchantDal = merchantDal; _users = users; _guard = guard;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);

        var list = _subDal.GetAll().OrderBy(s => s.SubscriptionId).ToList();

        ViewBag.MySid = sid;
        ViewBag.CanManage = isSysAdmin; 
        ViewBag.IsSysAdmin = isSysAdmin;
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        var sub = _subDal.GetById(id);
        if (sub is null) return NotFound();

        // FORBID YOK: herkes görebilir, sadece yönetim butonlarını kapat
        var usersCount = _users.Users.Count(u => u.SubscriptionId == id);
        var firmsCount = _merchantDal.GetList(m => m.SubscriptionId == id).Count;

        ViewBag.CanManage = isSysAdmin;     // << sadece Admin görecek
        ViewBag.UsersCount = usersCount;
        ViewBag.FirmsCount = firmsCount;

        return PartialView("_SubscriptionDetailsModal", sub);
    }

    // ADMIN: Yeni abonelik
    public class SubscriptionCreateVm
    {
        [Required, StringLength(100)]
        public string Name { get; set; }

        [Required]
        public DateTime StartAt { get; set; }

        public DateTime? EndAt { get; set; }

        public bool IsActive { get; set; } = true;

        [Range(1, 10000)]
        public int MaxMerchants { get; set; } = 10;

        [Range(1, 100000)]
        public int MaxUsers { get; set; } = 30;
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public IActionResult Create()
        => View(new SubscriptionCreateVm
        {
            StartAt = DateTime.UtcNow,
            EndAt = DateTime.UtcNow.AddMonths(6),
            IsActive = true,
            MaxMerchants = 10,
            MaxUsers = 30
        });

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(SubscriptionCreateVm vm)
    {
        if (vm.EndAt.HasValue && vm.EndAt.Value < vm.StartAt)
            ModelState.AddModelError(nameof(vm.EndAt), "Bitiş tarihi başlangıçtan önce olamaz.");
        if (!ModelState.IsValid) return View(vm);

        _subDal.Insert(new Subscription
        {
            Name = vm.Name,
            StartAt = vm.StartAt,
            EndAt = vm.EndAt,
            IsActive = vm.IsActive,
            MaxMerchants = vm.MaxMerchants,
            MaxUsers = vm.MaxUsers
        });
        TempData["msg"] = "Abonelik eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Update(Subscription m)
    {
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

    [HttpGet]
    public async Task<IActionResult> Firms(int id)
    {
        var (me, sid, isSysAdmin, isTenantAdmin) = await _guard.WhoAmI(User);
        var firms = _merchantDal.GetList(m => m.SubscriptionId == id)
            .OrderBy(m => m.MerchantId).ToList();
        ViewBag.SubscriptionId = id;
        ViewBag.CanManage = isSysAdmin;    // sadece Admin olursa ileride ekle/düzenle butonu gösterirsin
        return View("FirmsOfSubscription", firms);
    }
}