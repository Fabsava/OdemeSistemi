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

    public MyInvoicesController(IInvoiceDal invDal, IInvoiceItemDal itemDal, IPaymentService paymentService, UserManager<ApplicationUser> userManager, IMerchantService merchantService)
    {
        _invDal = invDal; _itemDal = itemDal; _paymentService = paymentService; _userManager = userManager;
        _merchantService = merchantService;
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

        // items null gelmesin
        var items = _itemDal.GetList(i => i.InvoiceId == id) ?? new List<InvoiceItem>();
        ViewBag.Items = items;

        var merchantName = (_merchantService.GetById(inv.MerchantId)).MerchantName; // varsa al
        if (string.IsNullOrWhiteSpace(merchantName))
        {
        }
        ViewBag.MerchantName = merchantName ?? "-";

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