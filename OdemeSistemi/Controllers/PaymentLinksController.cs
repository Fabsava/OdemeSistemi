using BusinessLayer.Models;
using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using DataAccessLayer.Repositories;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OdemeSistemi.Models;
using System.Text.RegularExpressions;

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
    [HttpGet]
    public async Task<IActionResult> Open(string slug, CancellationToken ct)
    {
        var link = _linkDal.GetList(l => l.Slug == slug && l.IsActive).FirstOrDefault();
        if (link is null) return NotFound();

        if (link.ExpiresAt.HasValue && link.ExpiresAt.Value < DateTime.Now)
            return View("Open", new PaymentLinkOpenViewModel { Slug = slug, Html = "<div class='alert alert-warning'>Bağlantı süresi dolmuş.</div>" });

        var m = Regex.Match(slug ?? "", @"^p(?<id>\d+)-");
        if (!m.Success)
            return View("Open", new PaymentLinkOpenViewModel { Slug = slug, Html = "<div class='alert alert-danger'>Geçersiz bağlantı.</div>" });

        var paymentId = int.Parse(m.Groups["id"].Value);
        var payment = _paymentService.GetById(paymentId);
        if (payment is null)
            return View("Open", new PaymentLinkOpenViewModel { Slug = slug, Html = "<div class='alert alert-danger'>Ödeme bulunamadı.</div>" });

        var basket = new List<BasketItem> { new BasketItem("Monthly Statement Payment", payment.Amount, 1) };
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
        var email = ""; // istersen login kullanıcıdan çek

        var res = await _paymentService.StartAsync(paymentId, ip, email, basket, ct);

        return View("Open", new PaymentLinkOpenViewModel
        {
            PaymentId = paymentId,
            Slug = slug,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Html = res.HtmlFormOrRedirectUrl ?? "<div class='alert alert-warning'>Ödeme formu alınamadı.</div>"
        });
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
