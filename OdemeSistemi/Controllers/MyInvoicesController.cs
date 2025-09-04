using BusinessLayer.Models;
using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace OdemeSistemi.Controllers;
[Authorize]
public class MyInvoicesController : Controller
{
    private readonly IInvoiceDal _invDal;
    private readonly IInvoiceItemDal _itemDal;
    private readonly IPaymentService _paymentService;
    private readonly IMerchantService _merchantService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IInstallmentPlanDal _planDal;
    private readonly IInstallmentItemDal _insItemDal;
    private readonly IPaymentRoutingDal _routeDal;
    public MyInvoicesController(IInvoiceDal invDal, IInvoiceItemDal itemDal, IPaymentService paymentService, UserManager<ApplicationUser> userManager, IMerchantService merchantService, IInstallmentPlanDal planDal, IInstallmentItemDal insItemDal, IPaymentRoutingDal routeDal)
    {
        _invDal = invDal; _itemDal = itemDal; _paymentService = paymentService; _userManager = userManager;
        _merchantService = merchantService;
        _planDal = planDal;
        _insItemDal = insItemDal;
        _routeDal = routeDal;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        var list = _invDal.GetList(x => x.UserId == user!.Id).OrderByDescending(x => x.CreatedAt).ToList();
        return View(list);
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        var inv = _invDal.GetById(id);
        if (inv is null || inv.UserId != user!.Id) return NotFound();

        var items = _itemDal.GetList(i => i.InvoiceId == id) ?? new List<InvoiceItem>();
        ViewBag.Items = items;

        var merchantName = (_merchantService.GetById(inv.MerchantId)).MerchantName;
        ViewBag.MerchantName = string.IsNullOrWhiteSpace(merchantName) ? "-" : merchantName;

        // TAKSİT: varsa planı bul ve kalan tutarı hesapla
        var plan = _planDal.GetList(p => p.InvoiceId == id && p.Status == "Active")
            .OrderByDescending(p => p.InstallmentPlanId)
            .FirstOrDefault();

        if (plan != null)
        {
            var ii = _insItemDal.GetList(x => x.InstallmentPlanId == plan.InstallmentPlanId);
            var remaining = ii.Sum(x => Math.Max(0m, (x.Principal + x.Interest + x.Fee) - x.PaidAmount));

            ViewBag.HasPlan = true;
            ViewBag.PlanId = plan.InstallmentPlanId;
            ViewBag.Remaining = remaining;            // ekranda göstereceğiz
            ViewBag.FullyPaid = remaining <= 0.01m;   // istemezsen çıkar
        }
        else
        {
            ViewBag.HasPlan = false;
            ViewBag.Remaining = inv.Status == "Paid" ? 0m : inv.Total;
            ViewBag.FullyPaid = inv.Status == "Paid";
        }
        var routedIds = _routeDal.GetList(r => r.InvoiceId == id)
            .Select(r => r.PaymentId)
            .Distinct()
            .ToList();

        var allReceiptIds = new List<int>();
        if (inv.PaymentId.HasValue) allReceiptIds.Add(inv.PaymentId.Value); // tek seferde ödemiş olabilir
        allReceiptIds.AddRange(routedIds);
        allReceiptIds = allReceiptIds.Distinct().OrderBy(x => x).ToList();

        ViewBag.ReceiptPaymentIds = allReceiptIds;
        ViewBag.HasReceipts = allReceiptIds.Any();
        return View(inv);
    }


    // "Öde" butonu (Payment oluşturup Pay sayfasına gönder)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(int id, CancellationToken ct)
    {
        try
        {
            var user = await _userManager.GetUserAsync(User);
            var inv = _invDal.GetById(id);
            if (inv is null || inv.UserId != user!.Id || inv.Status != "Unpaid") return BadRequest();

            var p = new Payment
            {
                MerchantId = inv.MerchantId,
                UserId = user!.Id,
                Amount = inv.Total,
                Currency = inv.Currency,
                Status = "Pending",
                PaymentMethod = "Kart",
                CreatedAt = DateTime.Now
            };
            _paymentService.Add(p);

            // Faturayı ödemeye bağla
            inv.PaymentId = p.PaymentId;
            _invDal.Update(inv);

            // Sepet: fatura kalemlerinden oluştur (PayTR için user_basket)
            var items = _itemDal.GetList(i => i.InvoiceId == inv.InvoiceId);
            var basket = items.Any()
                ? items.Select(i => new BasketItem(i.Name, i.UnitPrice, i.Quantity)).ToList()
                : new List<BasketItem> { new($"Fatura #{inv.InvoiceId}", inv.Total, 1) };

            TempData["CustomerEmail"] = user.Email ?? "";
            TempData["BasketJson"] = JsonSerializer.Serialize(basket);

            return RedirectToAction("Pay", "Payments", new { id = p.PaymentId });
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            throw;
        }
    }
}