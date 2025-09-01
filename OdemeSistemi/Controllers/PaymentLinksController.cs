using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace OdemeSistemi.Controllers;

public class PaymentLinksController : Controller
{
    private readonly IPaymentLinkDal _linkDal;
    private readonly IMerchantService _merchantService;
    private readonly IPaymentService _paymentService;
    private readonly UserManager<ApplicationUser> _userManager;

    public PaymentLinksController(
        IPaymentLinkDal linkDal,
        IMerchantService merchantService,
        IPaymentService paymentService,
        UserManager<ApplicationUser> userManager)
    {
        _linkDal = linkDal;
        _merchantService = merchantService;
        _paymentService = paymentService;
        _userManager = userManager;
    }

    // İşyeri panelinden link oluştur
    [HttpGet]
    public IActionResult Create()
    {
        ViewBag.Merchants = _merchantService.GetAll();
        return View(new PaymentLink { Amount = 49.90m, Currency = "TL", Description = "Ürün/Servis" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(PaymentLink link)
    {
        if (string.IsNullOrWhiteSpace(link.Slug))
            link.Slug = Guid.NewGuid().ToString("N")[..8];

        link.IsActive = true;
        _linkDal.Insert(link);
        return RedirectToAction(nameof(Details), new { slug = link.Slug });
    }

    // Müşteriye gönderilecek sayfa
    [HttpGet("/paylink/{slug}")]
    [AllowAnonymous]
    public IActionResult Details(string slug)
    {
        var link = _linkDal.GetList(x => x.Slug == slug && x.IsActive).FirstOrDefault();
        if (link is null) return NotFound("Link bulunamadı.");
        if (link.ExpiresAt is not null && link.ExpiresAt < DateTime.Now) return BadRequest("Link süresi dolmuş.");
        if (link.MaxUses > 0 && link.Uses >= link.MaxUses) return BadRequest("Link kullanım limiti dolmuş.");
        return View(link);
    }

    // Linkten ödeme başlat
    [HttpPost("/paylink/{slug}/start")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartFromLink(string slug, string customerEmail, CancellationToken ct)
    {
        var link = _linkDal.GetList(x => x.Slug == slug && x.IsActive).FirstOrDefault();
        if (link is null) return NotFound("Link bulunamadı.");

        // email'e göre user bul/oluştur
        var email = (customerEmail ?? "").Trim();
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            var uname = email.Contains('@') ? email[..email.IndexOf('@')] : email;
            user = new ApplicationUser
            {
                UserName = uname,
                Email = email,
                EmailConfirmed = true,
                FullName = uname,
                IsCompany = false,
                CompanyName = "Bireysel"
            };
            var res = await _userManager.CreateAsync(user, "User123*");
            if (!res.Succeeded) return BadRequest("Kullanıcı oluşturulamadı.");
        }

        var p = new Payment
        {
            MerchantId = link.MerchantId,
            UserId = user.Id,
            Amount = link.Amount,
            Currency = link.Currency,
            Status = "Pending",
            PaymentMethod = "Kart",
            CreatedAt = DateTime.Now
        };
        _paymentService.Add(p);

        // kullanım sayacı
        link.Uses += 1;
        _linkDal.Update(link);

        TempData["CustomerEmail"] = email;
        return RedirectToAction("Pay", "Payments", new { id = p.PaymentId });
    }
}
