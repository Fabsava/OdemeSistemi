using DataAccessLayer.Abstract;
using Microsoft.AspNetCore.Mvc;
using OdemeSistemi.Models;

namespace OdemeSistemi.Controllers;

public class DashboardController : Controller
{
    private readonly IPaymentDal _paymentDal;
    public DashboardController(IPaymentDal paymentDal) => _paymentDal = paymentDal;

    [HttpGet]
    public IActionResult Index()
    {
        var since = DateTime.Now.AddDays(-30);
        var all = _paymentDal.GetList(p => p.CreatedAt >= since);

        var vm = new DashboardVm
        {
            TotalCount = all.Count,
            SuccessCount = all.Count(x => x.Status == "Success"),
            FailedCount = all.Count(x => x.Status == "Failed"),
            Volume = all.Where(x => x.Status == "Success").Sum(x => x.Amount),
            Latest = all.OrderByDescending(x => x.CreatedAt).Take(10).ToList()
        };
        return View(vm);
    }
}