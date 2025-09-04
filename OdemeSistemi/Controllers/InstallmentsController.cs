using BusinessLayer.Services;
using BusinessLayer.Utils;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using EntityLayer.Enum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace OdemeSistemi.Controllers;
[Authorize]
public class InstallmentsController : Controller
{
    private readonly IInvoiceDal _invDal;
    private readonly IMerchantDal _merchantDal;
    private readonly IInstallmentPlanDal _planDal;
    private readonly IInstallmentItemDal _itemDal;
    private readonly IPaymentDal _paymentDal;
    private readonly IPaymentRoutingDal _routeDal;
    private readonly IPaymentService _paymentService;
    private readonly IInstallmentService _installments;

    public InstallmentsController(
        IInvoiceDal invDal, IMerchantDal merchantDal,
        IInstallmentPlanDal planDal, IInstallmentItemDal itemDal,
        IPaymentDal paymentDal, IPaymentRoutingDal routeDal,
        IPaymentService paymentService, IInstallmentService installments)
    {
        _invDal = invDal; _merchantDal = merchantDal;
        _planDal = planDal; _itemDal = itemDal;
        _paymentDal = paymentDal; _routeDal = routeDal;
        _paymentService = paymentService; _installments = installments;
    }

    [HttpGet]
    public IActionResult Create(int invoiceId)
    {
        var inv = _invDal.GetById(invoiceId);
        if (inv is null) return NotFound();
        ViewBag.Invoice = inv;
        return View(); 
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(
    int invoiceId,
    int count,
    string monthlyRate,                 // "0,50" veya "0.50" gelebilir
    int deferMonths,
    string feePerInstallment,
    string upfrontDiscountPercent,
    DateTime? upfrontUntil)
    {
        var inv = _invDal.GetById(invoiceId);
        if (inv is null) return NotFound();

        decimal pctMonthly = ParseDecimal(monthlyRate);           // 0,50 -> 0.50
        decimal fee = ParseDecimal(feePerInstallment);
        decimal upfrontPct = ParseDecimal(upfrontDiscountPercent);

        // yüzde -> oran
        var r = pctMonthly / 100m;

        var firstDue = (inv.CreatedAt == default ? DateTime.Now : inv.CreatedAt)
                       .Date.AddMonths(Math.Max(1, deferMonths));

        var rows = InstallmentCalculator.BuildAmortizedSchedule(
            principal: inv.Total,
            monthlyRate: r,
            count: count,
            feePerInstallment: fee,
            firstDueDate: firstDue
        );

        var plan = new InstallmentPlan
        {
            InvoiceId = inv.InvoiceId,
            Principal = inv.Total,
            MonthlyRate = r,
            InstallmentCount = count,
            DeferMonths = deferMonths,
            UpfrontDiscountPercent = upfrontPct,
            UpfrontDiscountUntil = upfrontUntil,
            Currency = inv.Currency,
            Status = "Active",
            CreatedAt = DateTime.Now
        };
        _planDal.Insert(plan);

        int no = 1;
        foreach (var row in rows)
            _itemDal.Insert(new InstallmentItem
            {
                InstallmentPlanId = plan.InstallmentPlanId,
                No = no++,
                DueDate = row.DueDate,
                Principal = row.Principal,
                Interest = row.Interest,
                Fee = row.Fee,
                Status = "Unpaid"
            });

        TempData["msg"] = "Taksit planı oluşturuldu.";
        return RedirectToAction("Details", new { id = plan.InstallmentPlanId });
    }

    private static decimal ParseDecimal(string? s)
    {
        s = (s ?? "").Trim().Replace("%", "");
        // önce TR, olmazsa invariant dene
        if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.GetCultureInfo("tr-TR"), out var d))
            return d;
        if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var d2))
            return d2;
        throw new FormatException($"Geçersiz sayı: '{s}'");
    }



    [HttpGet]
    public IActionResult Details(int id)
    {
        var plan = _planDal.GetById(id);
        if (plan is null) return NotFound();

        var items = _itemDal.GetList(x => x.InstallmentPlanId == id).OrderBy(x => x.No).ToList();
        ViewBag.Items = items;

        // servis yoksa:
        var remaining = items.Sum(i => Math.Max(0, (i.Principal + i.Interest + i.Fee) - i.PaidAmount));
        ViewBag.Remaining = remaining;

        return View(plan);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult PayItem(int itemId, decimal? amount = null)
    {
        var item = _itemDal.GetById(itemId);
        if (item is null) return NotFound();
        var plan = _planDal.GetById(item.InstallmentPlanId);
        if (plan is null) return NotFound();
        var inv = _invDal.GetById(plan.InvoiceId) ?? throw new Exception("Invoice not found");

        var payAmount = Math.Round(amount ?? item.Remaining, 2);

        // Sunucu tarafı güvenlikleri:
        if (payAmount <= 0) return BadRequest("Tutar hatalı.");
        if (payAmount > item.Remaining) payAmount = item.Remaining;        // fazla ödeme clamp
        if (payAmount + 0.009m < item.Remaining && plan.PlanType == InstallmentPlanType.Equal)
            return BadRequest("Kalan tutardan az kısmi ödeme kabul edilmez."); // kuralın buysa

        var p = new Payment
        {
            MerchantId = inv.MerchantId,
            UserId = inv.UserId,
            Amount = payAmount,
            Currency = plan.Currency,
            Status = "Pending",
            PaymentMethod = "Kart",
            CreatedAt = DateTime.Now
        };
        _paymentDal.Insert(p);

        _routeDal.Insert(new PaymentRouting
        {
            PaymentId = p.PaymentId,
            InstallmentPlanId = plan.InstallmentPlanId,
            TargetInstallmentItemId = item.InstallmentItemId,
            IntendedAmount = payAmount,
            InvoiceId = inv.InvoiceId
        });

        return RedirectToAction("Pay", "Payments", new { id = p.PaymentId });
    }


    // Erken kapama: gelecekteki faizleri sil
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Payoff(int planId)
    {
        var plan = _planDal.GetById(planId); if (plan is null) return NotFound();
        var inv = _invDal.GetById(plan.InvoiceId) ?? throw new Exception("Invoice not found");

        var payoff = await _installments.GetEarlyPayoffAmountAsync(planId, DateTime.Now);
        if (payoff <= 0) return RedirectToAction(nameof(Details), new { id = planId });

        var p = new Payment
        {
            MerchantId = inv.MerchantId,
            UserId = inv.UserId,
            Amount = payoff,
            Currency = plan.Currency,
            Status = "Pending",
            PaymentMethod = "Kart",
            CreatedAt = DateTime.Now
        };
        _paymentDal.Insert(p);

        _routeDal.Insert(new PaymentRouting
        {
            PaymentId = p.PaymentId,
            InstallmentPlanId = plan.InstallmentPlanId,
            IntendedAmount = payoff,
            InvoiceId = inv.InvoiceId
        });

        return RedirectToAction("Pay", "Payments", new { id = p.PaymentId });
    }

    // Peşin ödeme indirimi (varsa süresi içinde)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult PayUpfront(int planId)
    {
        var plan = _planDal.GetById(planId); if (plan is null) return NotFound();
        var inv = _invDal.GetById(plan.InvoiceId) ?? throw new Exception("Invoice not found");

        var now = DateTime.Now;
        if (!(plan.UpfrontDiscountPercent > 0 && plan.UpfrontDiscountUntil.HasValue && now <= plan.UpfrontDiscountUntil.Value))
            return BadRequest("Peşin indirim uygun değil.");

        var discounted = Math.Round(plan.Principal * (1 - plan.UpfrontDiscountPercent / 100m), 2);

        var p = new Payment
        {
            MerchantId = inv.MerchantId,
            UserId = inv.UserId,
            Amount = discounted,
            Currency = plan.Currency,
            Status = "Pending",
            PaymentMethod = "Kart",
            CreatedAt = DateTime.Now
        };
        _paymentDal.Insert(p);

        _routeDal.Insert(new PaymentRouting
        {
            PaymentId = p.PaymentId,
            InstallmentPlanId = plan.InstallmentPlanId,
            IntendedAmount = discounted,
            InvoiceId = inv.InvoiceId
        });

        return RedirectToAction("Pay", "Payments", new { id = p.PaymentId });
    }
}