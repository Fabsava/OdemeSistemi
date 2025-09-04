using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using EntityLayer.Enum;

namespace BusinessLayer.Manager;

public class InstallmentManager : IInstallmentService
{
    private readonly IInstallmentPlanDal _planDal;
    private readonly IInstallmentItemDal _itemDal;
    private readonly IInstallmentPaymentDal _payDal;
    private readonly IInvoiceDal _invDal;

    public InstallmentManager(IInstallmentPlanDal planDal, IInstallmentItemDal itemDal,
        IInstallmentPaymentDal payDal, IInvoiceDal invDal)
    {
        _planDal = planDal; _itemDal = itemDal; _payDal = payDal; _invDal = invDal;
    }

    public (decimal monthly, List<InstallmentItem> schedule) PreviewEqualPlan(
        decimal principal, int count, decimal monthlyRate, int deferMonths = 0, decimal feePerInstallment = 0m, DateTime? firstDue = null)
    {
        var schedule = new List<InstallmentItem>();
        if (count <= 0) return (0m, schedule);

        var r = monthlyRate;
        decimal monthly = r <= 0m ? Math.Round(principal / count, 2)
                                  : Math.Round(principal * (r / (1 - (decimal)Math.Pow(1 + (double)r, -count))), 2);

        var due0 = (firstDue ?? DateTime.Today).Date.AddMonths(deferMonths);
        var remainingPrincipal = principal;

        for (int i = 1; i <= count; i++)
        {
            var due = due0.AddMonths(i - 1);
            decimal interest = Math.Round(remainingPrincipal * r, 2);
            decimal fee = feePerInstallment;
            decimal principalPart = r <= 0 ? Math.Round(monthly, 2) : Math.Round(monthly - interest, 2);

            // son taksitte yuvarlama farkını anaparaya ekle
            if (i == count)
            {
                var sumPrevPrincipal = schedule.Sum(x => x.Principal);
                principalPart = Math.Round(principal - sumPrevPrincipal, 2);
            }

            schedule.Add(new InstallmentItem
            {
                No = i,
                DueDate = due,
                Principal = principalPart,
                Interest = interest,
                Fee = fee
            });

            remainingPrincipal = Math.Max(0, remainingPrincipal - principalPart);
        }

        return (monthly + feePerInstallment, schedule);
    }

    public InstallmentPlan CreateEqualPlan(int invoiceId, int count, decimal monthlyRate,
        int deferMonths = 0, decimal feePerInstallment = 0m, DateTime? firstDue = null,
        decimal upfrontDiscountPercent = 0m, DateTime? upfrontUntil = null)
    {
        var inv = _invDal.GetById(invoiceId) ?? throw new Exception("Invoice not found");
        var plan = new InstallmentPlan
        {
            InvoiceId = inv.InvoiceId,
            Principal = inv.Total,
            MonthlyRate = monthlyRate,
            InstallmentCount = count,
            DeferMonths = deferMonths,
            UpfrontDiscountPercent = upfrontDiscountPercent,
            UpfrontDiscountUntil = upfrontUntil,
            PlanType = deferMonths > 0 ? InstallmentPlanType.EqualDeferred : InstallmentPlanType.Equal,
            Currency = inv.Currency
        };
        _planDal.Insert(plan);

        var (_, rows) = PreviewEqualPlan(inv.Total, count, monthlyRate, deferMonths, feePerInstallment, firstDue);
        foreach (var r in rows)
        {
            r.InstallmentPlanId = plan.InstallmentPlanId;
            _itemDal.Insert(r);
        }

        return plan;
    }

    public decimal GetRemainingAmount(int planId)
    {
        var items = _itemDal.GetList(x => x.InstallmentPlanId == planId);
        return Math.Round(items.Sum(x => x.Total - x.PaidAmount), 2);
    }

    public async Task<decimal> GetEarlyPayoffAmountAsync(int planId, DateTime when, CancellationToken ct = default)
    {
        var items = _itemDal.GetList(x => x.InstallmentPlanId == planId);
        decimal amount = 0m;

        foreach (var it in items)
        {
            var remaining = it.Total - it.PaidAmount;
            if (remaining <= 0) continue;

            if (it.DueDate.Date <= when.Date)
            {
                // vadesi geldi/geçti -> kalanının tamamı (anapara + faiz + ücret)
                amount += remaining;
            }
            else
            {
                // gelecekteki faiz/ücreti düş: yalnız anapara kısmının kalanını al
                var remainedPrincipal = Math.Max(0, it.Principal - Math.Min(it.PaidAmount, it.Principal));
                amount += remainedPrincipal;
            }
        }
        return Math.Round(amount, 2);
    }

    public async Task ApplyPaymentAsync(int planId, int paymentId, decimal amount, DateTime when, CancellationToken ct = default)
    {
        var items = _itemDal.GetList(x => x.InstallmentPlanId == planId)
                            .OrderBy(x => x.DueDate).ThenBy(x => x.No).ToList();
        var left = amount;

        foreach (var it in items)
        {
            if (left <= 0) break;

            var need = it.Total - it.PaidAmount;
            if (need <= 0) continue;

            // tahsilat sırası: geçmiş vade → faiz → ücret → anapara
            decimal interestRem = Math.Max(0, it.Interest - Math.Min(it.PaidAmount, it.Interest));
            decimal feeRem = Math.Max(0, it.Fee - Math.Min(Math.Max(0, it.PaidAmount - it.Interest), it.Fee));
            decimal prinPaidSoFar = Math.Max(0, it.PaidAmount - it.Interest - it.Fee);
            decimal principalRem = Math.Max(0, it.Principal - prinPaidSoFar);

            decimal payInterest = Math.Min(left, interestRem); left -= payInterest; it.PaidAmount += payInterest;
            if (payInterest > 0) _payDal.Insert(new InstallmentPayment { PaymentId = paymentId, InstallmentItemId = it.InstallmentItemId, Amount = payInterest });

            decimal payFee = Math.Min(left, feeRem); left -= payFee; it.PaidAmount += payFee;
            if (payFee > 0) _payDal.Insert(new InstallmentPayment { PaymentId = paymentId, InstallmentItemId = it.InstallmentItemId, Amount = payFee });

            decimal payPrin = Math.Min(left, principalRem); left -= payPrin; it.PaidAmount += payPrin;
            if (payPrin > 0) _payDal.Insert(new InstallmentPayment { PaymentId = paymentId, InstallmentItemId = it.InstallmentItemId, Amount = payPrin });

            if (it.PaidAmount >= it.Total - 0.01m)
            {
                it.PaidAmount = it.Total;
                it.Status = "Paid";
                it.PaidAt = when;
            }
            else if (it.PaidAmount > 0)
            {
                it.Status = "PartiallyPaid";
            }
            else
            {
                it.Status = (it.DueDate.Date < DateTime.Today) ? "Overdue" : "Unpaid";
            }

            _itemDal.Update(it);
        }

        // plan kapandı mı?
        if (GetRemainingAmount(planId) <= 0.01m)
        {
            var plan = _planDal.GetById(planId);
            if (plan != null && plan.Status != "Closed")
            {
                plan.Status = "Closed";
                _planDal.Update(plan);

                // bağlı fatura da "Paid" olsun
                var inv = _invDal.GetById(plan.InvoiceId);
                if (inv != null && inv.Status != "Paid")
                {
                    inv.Status = "Paid";
                    _invDal.Update(inv);
                }
            }
        }
    }
}