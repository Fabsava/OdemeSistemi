using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OdemeSistemi.Models;

namespace OdemeSistemi.Controllers;
[Authorize(Roles = "Merchant,Admin")]
public class MerchantInvoicesController : Controller
{
    private readonly IInvoiceDal _invDal;
    private readonly IInvoiceItemDal _itemDal;
    private readonly IMerchantService _merchantService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailSender _email; // bildirim atmak istersen
    private readonly IMerchantMemberDal _memberDal;
    private readonly IMerchantDal _merchantDal;
    private readonly IInstallmentPlanDal _planDal;
    private readonly TenantGuard _guard;
    public MerchantInvoicesController(
        IInvoiceDal invDal,
        IInvoiceItemDal itemDal,
        IMerchantService merchantService,
        UserManager<ApplicationUser> userManager,
        IEmailSender email, IMerchantMemberDal memberDal, IMerchantDal merchantDal, IInstallmentPlanDal planDal, TenantGuard guard)
    {
        _invDal = invDal;
        _itemDal = itemDal;
        _merchantService = merchantService;
        _userManager = userManager;
        _email = email;
        _memberDal = memberDal;
        _merchantDal = merchantDal;
        _planDal = planDal;
        _guard = guard;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? merchantId)
    {
        var (list, selected, isAdmin) = await GetAccessibleMerchantsAsync(merchantId);
        if (selected is null) return Content("Bu kullanıcıya bağlı firma bulunamadı.");

        var invoices = _invDal.GetList(x => x.MerchantId == selected.MerchantId)
            .OrderByDescending(x => x.CreatedAt).ToList();

        // NEW: bu listedeki faturalardan hangilerinin planı var?
        var invoiceIds = invoices.Select(i => i.InvoiceId).ToList();
        var plans = _planDal.GetList(p => invoiceIds.Contains(p.InvoiceId));
        var planInvoiceIdSet = new HashSet<int>(plans.Select(p => p.InvoiceId));

        ViewBag.PlanInvoiceIds = planInvoiceIdSet; // NEW

        ViewBag.IsAdmin = isAdmin;
        ViewBag.Merchants = list;
        ViewBag.SelectedMerchantId = selected.MerchantId;
        ViewBag.ForceMerchantName = selected.MerchantName;

        return View(invoices);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? merchantId)
    {
        var (list, selected, isAdmin) = await GetAccessibleMerchantsAsync(merchantId);
        if (selected is null) return Forbid();

        var me = await _userManager.GetUserAsync(User);
        var isSysAdmin = me != null && await _userManager.IsInRoleAsync(me, "Admin");
        if (!isSysAdmin)
        {
            if (!(me?.SubscriptionId is int sid) || sid != selected.SubscriptionId)
                return Forbid();
        }

        ViewBag.IsAdmin = isAdmin;
        ViewBag.Merchants = list;
        ViewBag.ForceMerchantId = selected.MerchantId;
        ViewBag.ForceMerchantName = selected.MerchantName;

        return View(new MerchantInvoiceCreateVm
        {
            MerchantId = selected.MerchantId,
            Title = "Hizmet Bedeli",
            ItemName = "Danışmanlık",
            Quantity = 1,
            UnitPrice = 500m,
            Currency = "TL"
        });
    }

    // Kaydet
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MerchantInvoiceCreateVm vm, CancellationToken ct)
    {

        var (list, selected, isAdmin) = await GetAccessibleMerchantsAsync(vm.MerchantId);
        if (selected is null) return Forbid();

        // Admin değilse, MerchantId'yi kendi erişebildiği ile kilitle
        vm.MerchantId = isAdmin ? vm.MerchantId : selected.MerchantId;

        ViewBag.IsAdmin = isAdmin; ViewBag.Merchants = list;
        ViewBag.ForceMerchantId = selected.MerchantId; ViewBag.ForceMerchantName = selected.MerchantName;

        ViewBag.Merchants = _merchantService.GetAll();
        if (!ModelState.IsValid) return View(vm);

        var me = await _userManager.GetUserAsync(User);
        var isSysAdmin = me != null && await _userManager.IsInRoleAsync(me, "Admin");
        var firm = _merchantDal.GetById(vm.MerchantId);
        if (firm is null) return NotFound();

        if (!isSysAdmin)
        {
            if (!(me?.SubscriptionId is int sid) || sid != firm.SubscriptionId)
                return Forbid();
        }
        // 1) Müşteri email'ine göre user bul/oluştur
        var user = await _userManager.FindByEmailAsync(vm.CustomerEmail);
        if (user is null)
        {
            var uname = vm.CustomerEmail.Contains('@') ? vm.CustomerEmail[..vm.CustomerEmail.IndexOf('@')] : vm.CustomerEmail;
            user = new ApplicationUser
            {
                UserName = uname,
                Email = vm.CustomerEmail,
                EmailConfirmed = true,
                FullName = vm.CustomerName ?? uname,
                IsCompany = false,
                CompanyName = "Bireysel"
            };
            var res = await _userManager.CreateAsync(user, "User123*");
            if (!res.Succeeded)
            {
                ModelState.AddModelError("", "Kullanıcı oluşturulamadı: " + string.Join(", ", res.Errors.Select(e => e.Description)));
                return View(vm);
            }
        }

        // 2) Fatura + Kalem
        var total = vm.Quantity * vm.UnitPrice;
        var inv = new Invoice
        {
            MerchantId = vm.MerchantId,
            UserId = user.Id,
            Title = vm.Title,
            Total = total,
            Currency = vm.Currency,
            Status = "Unpaid",
            CreatedAt = DateTime.Now
        };
        _invDal.Insert(inv);

        _itemDal.Insert(new InvoiceItem
        {
            InvoiceId = inv.InvoiceId,
            Name = vm.ItemName,
            Quantity = vm.Quantity,
            UnitPrice = vm.UnitPrice
        });

        // 3) (Opsiyonel) Müşteriye e-posta
        try
        {
            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                var html = $@"<p>Merhaba {user.FullName},</p>
<p><b>{inv.Total:0.00} {inv.Currency}</b> tutarında <i>{inv.Title}</i> başlıklı bir fatura oluşturuldu.</p>
<p>Giriş yaparak ""Faturalarım"" sayfasından ödeyebilirsiniz.</p>";
                await _email.SendAsync(user.Email, "Yeni Faturanız", html, "Yeni faturaniz olustu.", ct);
            }
        }
        catch { /* mail opsiyonel */ }

        TempData["msg"] = $"Fatura #{inv.InvoiceId} oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id = inv.InvoiceId });
    }
    private async Task<(List<Merchant> list, Merchant? selected, bool isAdmin)> GetAccessibleMerchantsAsync(int? requestedId = null)
    {
        var me = await _userManager.GetUserAsync(User);
        var isAdmin = me != null && await _userManager.IsInRoleAsync(me, "Admin");
        if (isAdmin)
        {
            var all = _merchantService.GetAll().Where(x => x.SubscriptionId == me.SubscriptionId).ToList();
            var sel = requestedId.HasValue ? all.FirstOrDefault(x => x.MerchantId == requestedId) : all.FirstOrDefault();
            return (all, sel, true);
        }

        var memberIds = _memberDal.GetList(x => x.UserId == me!.Id && x.IsActive).Select(x => x.MerchantId).ToList();
        var list = _merchantDal.GetList(m => memberIds.Contains(m.MerchantId)).Where(x=>x.SubscriptionId==me.SubscriptionId).ToList();
        var selected = requestedId.HasValue ? list.FirstOrDefault(x => x.MerchantId == requestedId) : list.FirstOrDefault();
        return (list, selected, false);
    }
    [HttpGet]
    public IActionResult Details(int id)
    {
        var inv = _invDal.GetById(id);
        if (inv is null) return NotFound();

        var items = _itemDal.GetList(i => i.InvoiceId == id) ?? new List<InvoiceItem>();
        ViewBag.Items = items;

        // NEW: plan bilgisi
        var plan = _planDal.GetList(p => p.InvoiceId == id)
            .OrderByDescending(p => p.InstallmentPlanId)
            .FirstOrDefault();
        ViewBag.HasPlan = plan != null;           // NEW
        ViewBag.PlanId = plan?.InstallmentPlanId; // NEW

        return View(inv);
    }

}