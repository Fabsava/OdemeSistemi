using BusinessLayer.Models;
using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using DataAccessLayer.Repositories;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OdemeSistemi.Models;

namespace OdemeSistemi.Controllers;

public class PaymentsController : Controller
{
    private readonly IMerchantService _merchantService;
    private readonly IPaymentService _paymentService;
    private readonly IPaymentDal _paymentDal;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IInvoiceDal _invoiceDal;
    private readonly IInvoiceItemDal _itemDal;
    private readonly IReceiptRenderer _receipt;
    private readonly IUserDal _userDal;
    public PaymentsController(
        IMerchantService merchantService,
        IPaymentService paymentService,
        IPaymentDal paymentDal,
        UserManager<ApplicationUser> userManager, IInvoiceDal invoiceDal, IInvoiceItemDal itemDal, IReceiptRenderer receipt, IUserDal userDal) 
    {
        _merchantService = merchantService;
        _paymentService = paymentService;
        _paymentDal = paymentDal;
        _userManager = userManager;
        _invoiceDal = invoiceDal;
        _itemDal = itemDal;
        _receipt = receipt;
        _userDal = userDal;
    }
    [HttpGet]
    [AllowAnonymous]
    public IActionResult New()
    {
        ViewBag.Merchants = _merchantService.GetAll();
        return View(new CreatePaymentViewModel { Amount = 10.00m });
    }
   
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> New(CreatePaymentViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Merchants = _merchantService.GetAll();
            return View(vm);
        }

        var email = vm.CustomerEmail?.Trim() ?? "";
        var user = await _userManager.FindByEmailAsync(email);
        if (user == null)
        {
            var uname = email.Contains('@') ? email[..email.IndexOf('@')] : email;
            user = new ApplicationUser
            {
                UserName = uname,
                Email = email,
                EmailConfirmed = true,
                FullName = uname,
                IsCompany = false,
                CompanyName = "Bireysel"   // CompanyName NOT NULL ise güvenlik
            };
            var res = await _userManager.CreateAsync(user, "User123*"); // dev/test şifresi
            if (!res.Succeeded)
            {
                var msg = string.Join("; ", res.Errors.Select(e => e.Description));
                ModelState.AddModelError("", "Kullanıcı oluşturulamadı: " + msg);
                ViewBag.Merchants = _merchantService.GetAll();
                return View(vm);
            }
        }
        var payment = new Payment
        {
            MerchantId = vm.MerchantId,
            UserId = user.Id,          // <-- EN ÖNEMLİ SATIR
            Amount = vm.Amount,
            Currency = "TL",
            Status = "Pending",
            PaymentMethod = "Kart",
            CreatedAt = DateTime.Now
        };
        _paymentService.Add(payment);

        // Müşteri email'ini TempData ile Pay aksiyonuna taşıyoruz (fake için yeterli)
        TempData["CustomerEmail"] = vm.CustomerEmail;
        return RedirectToAction(nameof(Pay), new { id = payment.PaymentId });
    }

    // Ödeme başlat + iFrame göster
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Pay(int id, CancellationToken ct)
    {
        var payment = _paymentService.GetById(id);
        if (payment is null) return NotFound();

        var email = (TempData["CustomerEmail"] as string) ?? "";
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";

        var basket = TempData["BasketJson"] is string bj
            ? System.Text.Json.JsonSerializer.Deserialize<List<BasketItem>>(bj) ?? new()
            : new List<BasketItem> { new("Order Payment", payment.Amount, 1) };

        var result = await _paymentService.StartAsync(id, ip, email, basket, ct);
        if (!result.Success)
        {
            ViewBag.Error = result.ErrorMessage ?? "Ödeme başlatılamadı.";
            return View("PayError");
        }

        // iFrame url: Fake adapter "/fake/paytr/checkout?paymentId=.."
        var vm = new PayViewModel
        {
            PaymentId = id,
            IframeUrl = result.HtmlFormOrRedirectUrl ?? "#"
        };
        return View(vm);
    }

    // PayTR callback (fake sayfa bu endpoint'e POST atıyor)
    [HttpPost("/payments/callback/paytr")]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> CallbackPaytr(CancellationToken ct)
    {
        var form = await Request.ReadFormAsync(ct);
        var data = form.ToDictionary(k => k.Key, v => v.Value.ToString());

        var merchantOid = data.TryGetValue("merchant_oid", out var oid) ? oid : null;
        if (string.IsNullOrWhiteSpace(merchantOid))
            return BadRequest("merchant_oid missing");

        var payment = _paymentDal.GetList(p => p.MerchantOid == merchantOid).FirstOrDefault();
        if (payment is null) return BadRequest("payment not found");

        await _paymentService.VerifyAsync(payment.PaymentId, data, null, ct);

        // PayTR beklediği için sade "OK" dönüyoruz
        return Content("OK", "text/plain");
    }

    // Sonuç ekranı (başarılı / başarısız)
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Result(int id)
    {
        var payment = _paymentService.GetById(id);
        if (payment is null) return NotFound();

        return View(payment);
    }

    [HttpGet("/payments/{id:int}/receipt")]
    public IActionResult Receipt(int id)
    {
        var p = _paymentDal.GetById(id);
        if (p is null) return NotFound();

        var merchant = _merchantService.GetById(p.MerchantId)!;
        var user = _userDal.GetById(p.UserId)!;
        var inv = _invoiceDal.GetList(x => x.PaymentId == p.PaymentId).FirstOrDefault();
        var items = inv != null ? _itemDal.GetList(i => i.InvoiceId == inv.InvoiceId) : Enumerable.Empty<InvoiceItem>();

        var bytes = _receipt.RenderPaymentReceipt(p, merchant, user, inv, items);
        var fileName = $"Makbuz-{p.PaymentId}.pdf";
        return File(bytes, "application/pdf", fileName);
    }
}