using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OdemeSistemi.Models;

namespace OdemeSistemi.Controllers;

public class StatementsController : Controller
{
    private readonly IStatementService _svc;
    private readonly IMerchantDal _merchantDal;
    private readonly UserManager<ApplicationUser> _userManager;
    public StatementsController(IStatementService svc, IMerchantDal merchantDal, UserManager<ApplicationUser> userManager)
    {
        _svc = svc;
        _merchantDal = merchantDal;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var me = await _userManager.GetUserAsync(User);
        if (me?.SubscriptionId == null)
            return View(new StatementsIndexVm()); // abonelik yoksa boş liste

        var names = _merchantDal.GetList(m =>
                m.SubscriptionId == me.SubscriptionId &&
                m.IsActive)
            .OrderBy(m => m.MerchantName)
            .Select(m => m.MerchantName)
            .ToList();

        var vm = new StatementsIndexVm
        {
            MerchantNames = names
        };
        return View(vm);
    }

    // /Statements/Generate?merchantName=&userEmail=&year=&month=
    [HttpPost]
    public async Task<IActionResult> Generate(
        string merchantName,
        string userEmail,
        int year,
        int month,
        string? note,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(merchantName) || string.IsNullOrWhiteSpace(userEmail))
            return BadRequest("Firma ve e-posta zorunlu.");

        var me = await _userManager.GetUserAsync(User);
        if (me?.SubscriptionId == null)
            return BadRequest("Abonelik bulunamadı.");

        // 1) Firma: sadece BENİM aboneliğimdeki firmalardan seçilebilir
        var merchant = _merchantDal.GetList(m =>
            m.SubscriptionId == me.SubscriptionId &&
            m.IsActive &&
            m.MerchantName == merchantName).FirstOrDefault();

        if (merchant == null)
            return BadRequest("Firma bulunamadı veya erişiminiz yok.");

        // 2) Müşteri: e-posta ile bul
        var payer = await _userManager.FindByEmailAsync(userEmail);
        if (payer == null)
            return BadRequest("Bu e-postayla kullanıcı bulunamadı.");

        // (opsiyonel) aynı aboneliğe bağlı olmasını istiyorsan:
        if (payer.SubscriptionId != me.SubscriptionId)
            return BadRequest("Kullanıcı sizin aboneliğinizde değil.");

        // 3) Statement oluştur + ödeme linki üret
        var st = await _svc.GenerateAsync(merchant.MerchantId, payer.Id, year, month, ct);
        var (payment, link) = await _svc.CreatePaymentAndLinkAsync(st.MonthlyStatementId, note, ct);

        var payUrl = Url.Action("Open", "PaymentLinks", new { slug = link.Slug }, Request.Scheme);
        return Json(new
        {
            ok = true,
            statementId = st.MonthlyStatementId,
            total = st.Subtotal - st.Discount + st.Surcharge,
            paymentId = payment.PaymentId,
            slug = link.Slug,
            payUrl
        });
    }

    [HttpGet]
    public IActionResult Pdf(int id)
    {
        var pdf = _svc.RenderPdf(id);
        return File(pdf, "application/pdf", $"Statement-{id}.pdf");
    }

    [HttpGet]
    public IActionResult Details(int id)
    {
        var st = _svc.GetById(id);
        var lines = _svc.GetLines(id);
        var vm = new StatementDetailsVm { Statement = st, Lines = lines };
        return View(vm);
    }
}