using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;

namespace BusinessLayer.Manager;

public class StatementManager : IStatementService
{
    private readonly IMonthlyStatementDal _stDal;
    private readonly IMonthlyStatementLineDal _lineDal;
    private readonly IInvoiceDal _invDal;
    private readonly IInvoiceItemDal _invItemDal;
    private readonly IMerchantDal _merchantDal;
    private readonly IUserDal _userDal;
    private readonly IPaymentDal _paymentDal;
    private readonly IPaymentLinkDal _linkDal;
    private readonly IPaymentRoutingDal _routeDal;
    private readonly IReceiptRenderer _receipt;

    public StatementManager(
        IMonthlyStatementDal stDal,
        IMonthlyStatementLineDal lineDal,
        IInvoiceDal invDal,
        IInvoiceItemDal invItemDal,
        IMerchantDal merchantDal,
        IUserDal userDal,
        IPaymentDal paymentDal,
        IPaymentLinkDal linkDal,
        IPaymentRoutingDal routeDal,
        IReceiptRenderer receipt)
    {
        _stDal = stDal;
        _lineDal = lineDal;
        _invDal = invDal;
        _invItemDal = invItemDal;
        _merchantDal = merchantDal;
        _userDal = userDal;
        _paymentDal = paymentDal;
        _linkDal = linkDal;
        _routeDal = routeDal;
        _receipt = receipt;
    }

    public MonthlyStatement GetById(int id) => _stDal.GetById(id);
    public List<MonthlyStatementLine> GetLines(int id) => _lineDal.GetByStatementId(id);

    public async Task<MonthlyStatement> GenerateAsync(int merchantId, int userId, int year, int month, CancellationToken ct = default)
    {
        var st = _stDal.GetByKey(merchantId, userId, year, month);

        // Var ve Paid ise dokunma
        if (st is not null && st.Status == "Paid")
            return st;

        // Yoksa oluştur
        if (st is null)
        {
            st = new MonthlyStatement
            {
                MerchantId = merchantId,
                UserId = userId,
                Year = year,
                Month = month,
                Status = "Issued",
                Currency = "TL",
                IssuedAt = DateTime.Now,
                StatementNo = $"MS-{year}{month:00}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}"
            };
            _stDal.Insert(st); // ID üret
        }
        else
        {
            // yeniden hesaplanacaksa eski satırları temizle
            var olds = _lineDal.GetByStatementId(st.MonthlyStatementId);
            foreach (var l in olds) _lineDal.Delete(l);
        }

        var start = new DateTime(year, month, 1);
        var end = start.AddMonths(1);

        // ay içindeki ödenmemiş faturalar (CreatedAt var)
        var invs = _invDal.GetList(i =>
            i.MerchantId == merchantId &&
            i.UserId == userId &&
            i.Status != "Paid" &&
            i.CreatedAt >= start && i.CreatedAt < end);

        decimal subtotal = 0m;

        foreach (var inv in invs)
        {
            var items = _invItemDal.GetList(x => x.InvoiceId == inv.InvoiceId) ?? new List<InvoiceItem>();
            var amount = items.Sum(x => (x.UnitPrice * x.Quantity));
            subtotal += amount;

            _lineDal.Insert(new MonthlyStatementLine
            {
                MonthlyStatementId = st.MonthlyStatementId,
                InvoiceId = inv.InvoiceId,
                Description = $"Invoice #{inv.InvoiceId}",
                InvoiceDate = inv.CreatedAt, // InvoiceDate yok
                DueDate = null,               // DueDate yok
                Amount = amount
            });
        }

        st.Subtotal = subtotal;
        st.Discount = 0m;
        st.Surcharge = 0m;
        _stDal.Update(st);

        return st;
    }

    public async Task<(Payment payment, PaymentLink link)> CreatePaymentAndLinkAsync(int statementId, string? description, CancellationToken ct = default)
    {
        var st = _stDal.GetById(statementId) ?? throw new Exception("Statement not found");
        if (st.Status == "Paid") throw new Exception("Statement already paid");

        var total = st.Subtotal - st.Discount + st.Surcharge;

        var payment = new Payment
        {
            MerchantId = st.MerchantId,
            UserId = st.UserId,
            Amount = total,
            Currency = st.Currency,
            Status = "Created",
            CreatedAt = DateTime.Now,
            MerchantOid = $"STMT-{st.MonthlyStatementId}"
        };
        _paymentDal.Insert(payment);

        // statement'a bağla
        _routeDal.Insert(new PaymentRouting
        {
            PaymentId = payment.PaymentId,
            StatementId = st.MonthlyStatementId
        });

        // PaymentLink: PaymentId alanın yok → paymentId'yi Slug'a göm
        var slug = $"p{payment.PaymentId}-{st.Year}{st.Month:00}-{Guid.NewGuid().ToString("N")[..6]}";
        var link = new PaymentLink
        {
            MerchantId = st.MerchantId,
            Slug = slug,
            Amount = payment.Amount,
            Currency = payment.Currency,
            Description = description ?? $"Toplu Tahsilat {st.Year}-{st.Month:00}",
            IsActive = true,
            CreatedAt = DateTime.Now
        };
        _linkDal.Insert(link);

        return (payment, link);
    }

    public async Task MarkPaidAsync(int statementId, int paymentId, DateTime paidAt, CancellationToken ct = default)
    {
        var st = _stDal.GetById(statementId) ?? throw new Exception("Statement not found");
        if (st.Status == "Paid") return;

        st.Status = "Paid";
        st.PaidAt = paidAt;
        _stDal.Update(st);

        var lines = _lineDal.GetByStatementId(statementId);
        foreach (var ln in lines)
        {
            var inv = _invDal.GetById(ln.InvoiceId);
            if (inv is null) continue;
            if (!string.Equals(inv.Status, "Paid", StringComparison.OrdinalIgnoreCase))
            {
                inv.Status = "Paid";
                inv.PaymentId ??= paymentId; // PaidAt yok
                _invDal.Update(inv);
            }
        }
    }

    public byte[] RenderPdf(int id)
    {
        var st = _stDal.GetById(id) ?? throw new Exception("Statement not found");
        var lines = _lineDal.GetByStatementId(id);
        var m = _merchantDal.GetById(st.MerchantId);
        var u = _userDal.GetById(st.UserId);
        return _receipt.RenderMonthlyStatement(st, m!, u, lines); 
    }
}
