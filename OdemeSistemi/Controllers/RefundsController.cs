using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Microsoft.AspNetCore.Mvc;

namespace OdemeSistemi.Controllers;

public class RefundsController : Controller
{
    private readonly IPaymentService _paymentService;
    private readonly IRefundDal _refundDal;

    public RefundsController(IPaymentService paymentService, IRefundDal refundDal)
    {
        _paymentService = paymentService; _refundDal = refundDal;
    }

    [HttpPost("/payments/{id:int}/refund")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int id, decimal amount, CancellationToken ct)
    {
        var res = await _paymentService.RefundAsync(id, amount, ct);
        _refundDal.Insert(new Refund { PaymentId = id, Amount = amount, Status = res.Success ? "Success" : "Failed" });
        return RedirectToAction("Result", "Payments", new { id });
    }
}