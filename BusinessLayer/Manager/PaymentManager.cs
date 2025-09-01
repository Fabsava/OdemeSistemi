using BusinessLayer.Models;
using BusinessLayer.Providers;
using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Hubs;
using Microsoft.AspNetCore.SignalR;
using static BusinessLayer.Models.PaymentDtos;

namespace BusinessLayer.Manager;

public class PaymentManager : IPaymentService
{
    private readonly IPaymentDal _paymentDal;
    private readonly IMerchantDal _merchantDal;
    private readonly IPaymentDetailDal _detailDal;
    private readonly ITransactionLogDal _logDal;
    private readonly IPaymentProviderResolver _resolver;
    private readonly IUserDal _userDal;
    private readonly IWebhookNotifier _webhook;
    private readonly IEmailSender _email;
    private readonly IInvoiceDal _invoiceDal;
    private readonly IHubContext<PaymentHub> _hub;
    private readonly ILedgerService _ledger;
    public PaymentManager(
        IPaymentDal paymentDal,
        IMerchantDal merchantDal,
        IPaymentDetailDal detailDal,
        ITransactionLogDal logDal,
        IPaymentProviderResolver resolver,
        IUserDal userDal, IWebhookNotifier webhook, IEmailSender email, IInvoiceDal invoiceDal, IHubContext<PaymentHub> hub, ILedgerService ledger) // NEW
    {
        _paymentDal = paymentDal;
        _merchantDal = merchantDal;
        _detailDal = detailDal;
        _logDal = logDal;
        _resolver = resolver;
        _userDal = userDal; // NEW
        _webhook = webhook;
        _email = email;
        _invoiceDal = invoiceDal;
        _hub = hub;
        _ledger = ledger;
    }

    public void Add(Payment payment) => _paymentDal.Insert(payment);
    public void Update(Payment payment) => _paymentDal.Update(payment);
    public void Delete(Payment payment) => _paymentDal.Delete(payment);
    public Payment GetById(int id) => _paymentDal.GetById(id);
    public List<Payment> GetAll() => _paymentDal.GetAll();


    public async Task<PaymentResult> StartAsync(int paymentId, CancellationToken ct = default)
    {
        var payment = _paymentDal.GetById(paymentId) ?? throw new Exception("Payment not found");

        // Email: Identity User’dan oku (bulunamazsa boş bırak)
        var userEmail = _userDal.GetById(payment.UserId)?.Email ?? "";

        // IP: Controller yoksa gerçek IP alamayız; PayTR sandbox’ta 127.0.0.1 genelde sorun etmez.
        const string fallbackIp = "127.0.0.1";

        // Sepet: Tek kalem “Order Payment” olarak toplu tutar (PayTR user_basket zorunlu)
        var basket = new List<BasketItem>
        {
            new BasketItem("Order Payment", payment.Amount, 1)
        };

        return await StartAsync(paymentId, fallbackIp, userEmail, basket, ct);
    }

    public async Task<PaymentResult> StartAsync(int paymentId, string customerIp, string customerEmail, List<BasketItem> basket, CancellationToken ct = default)
    {
        var payment = _paymentDal.GetById(paymentId) ?? throw new Exception("Payment not found");
        var merchant = _merchantDal.GetById(payment.MerchantId) ?? throw new Exception("Merchant not found");

        var provider = _resolver.Resolve((PaymentProviderType)merchant.ProviderType);

        var req = new PaymentRequest
        {
            PaymentId = payment.PaymentId,
            Amount = payment.Amount,
            Currency = "TL",
            ConversationId = $"p-{payment.PaymentId}",
            ReturnUrl = merchant.OkUrl ?? merchant.CallbackUrl,
            CallbackUrl = merchant.CallbackUrl,
            CustomerEmail = customerEmail,
            CustomerIp = customerIp,
            Basket = basket
        };

        var result = await provider.CreatePaymentAsync(req, ct);

        _logDal.Insert(new TransactionLog
        {
            PaymentId = paymentId,
            Message = $"PayTR start => {result.Status} ({(result.Success ? "OK" : result.ErrorMessage)})",
            LogDate = DateTime.Now
        });

        if (result.Success)
        {
            payment.Status = "Pending";
            payment.ProviderToken = result.HtmlFormOrRedirectUrl; // iFrame src’yi kaydetmek opsiyonel
            payment.MerchantOid = payment.MerchantOid is { Length: > 0 } ? payment.MerchantOid : $"P{payment.PaymentId}{DateTime.UtcNow:yyyyMMddHHmmssfff}";
            _paymentDal.Update(payment);
        }
        else
        {
            payment.Status = "Failed";
            _paymentDal.Update(payment);
        }

        return result;
    }

    public async Task<VerifyCallbackResult> VerifyAsync(int paymentId, IDictionary<string, string> form, string? rawBody, CancellationToken ct = default)
    {
        var payment = _paymentDal.GetById(paymentId) ?? throw new Exception("Payment not found");
        var merchant = _merchantDal.GetById(payment.MerchantId) ?? throw new Exception("Merchant not found");

        var provider = _resolver.Resolve((PaymentProviderType)merchant.ProviderType);
        var ver = await provider.VerifyCallbackAsync(form, rawBody, ct);


        // using OdemeSistemi.Hubs;   // PaymentHub için
        // ...

        if (ver.Verified)
        {
            // daha önce final değilse (Success/Failed) güncelle
            var wasFinal = string.Equals(payment.Status, "Success", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(payment.Status, "Failed", StringComparison.OrdinalIgnoreCase);

            if (!wasFinal)
            {
                payment.Status = ver.Status;
                if (ver.Status == "Success") payment.CompletedAt = DateTime.Now;
                payment.ProviderTransactionId ??= ver.ProviderTransactionId;
                _paymentDal.Update(payment);

                // sadece ilk kez Success’e geçince tetikle
                var transitionedToSuccess = string.Equals(ver.Status, "Success", StringComparison.OrdinalIgnoreCase);

                if (transitionedToSuccess)
                {
                    // 1) Kullanıcıya makbuz e-postası
                    var u = _userDal.GetById(payment.UserId);
                    if (!string.IsNullOrWhiteSpace(u?.Email))
                    {
                        var html = $@"
                    <h3>Ödemeniz Alındı</h3>
                    <p>Merhaba {u.FullName},</p>
                    <p><b>{payment.Amount:0.00} {payment.Currency}</b> tutarındaki ödemeniz başarıyla tamamlandı.</p>
                    <p>İşlem No: <b>{payment.PaymentId}</b><br/>
                    Tarih: {payment.CompletedAt}</p>
                    <p>Teşekkürler.</p>";
                        await _email.SendAsync(u.Email, "Ödeme Makbuzu", html, "Ödemeniz alındı.", ct);
                    }

                    // 2) Webhook
                    await _webhook.NotifyPaymentAsync(payment, ct);

                    // 3) İlgili faturaları Paid yap + id'leri topla
                    var invs = _invoiceDal.GetList(x => x.PaymentId == payment.PaymentId);
                    var changedIds = new List<int>();
                    foreach (var inv in invs)
                    {
                        if (inv.Status != "Paid")
                        {
                            inv.Status = "Paid";
                            _invoiceDal.Update(inv);
                            changedIds.Add(inv.InvoiceId);
                        }
                    }
                    await _ledger.AddPaymentSuccessAsync(payment, ct);
                    // 4) SignalR yayınları: Firma listesi + tekil fatura sayfaları
                    try
                    {
                        var payer = _userDal.GetById(payment.UserId);

                        // Firma paneli (liste) için
                        await _hub.Clients
                            .Group(PaymentHub.MerchantGroup(payment.MerchantId))   // GroupName kullanıyorsan onu koy
                            .SendAsync("PaymentUpdated", new
                            {
                                paymentId = payment.PaymentId,
                                amount = payment.Amount,
                                currency = payment.Currency,
                                userEmail = payer?.Email,
                                completedAt = payment.CompletedAt?.ToString("O"),
                                invoiceIds = changedIds
                            }, ct);

                        // Tekil fatura sayfaları için
                        foreach (var id in changedIds)
                        {
                            await _hub.Clients
                                .Group(PaymentHub.InvoiceGroup(id))
                                .SendAsync("InvoicePaid", new { invoiceId = id, paymentId = payment.PaymentId }, ct);
                        }

                        _logDal.Insert(new TransactionLog
                        {
                            PaymentId = payment.PaymentId,
                            Message = $"HUB SENT to merchant:{payment.MerchantId} invs:[{string.Join(",", changedIds)}]",
                            LogDate = DateTime.Now
                        });
                    }
                    catch (Exception ex)
                    {
                        _logDal.Insert(new TransactionLog
                        {
                            PaymentId = payment.PaymentId,
                            Message = "HUB FAIL: " + ex.Message,
                            LogDate = DateTime.Now
                        });
                    }
                }
            }
        }




        _logDal.Insert(new TransactionLog
        {
            PaymentId = paymentId,
            Message = $"PayTR verify => {(ver.Verified ? "verified" : "bad-hash")} status:{ver.Status}",
            LogDate = DateTime.Now
        });

        return ver;
    }

    public async Task<RefundResult> RefundAsync(int paymentId, decimal amount, CancellationToken ct = default)
    {
        var payment = _paymentDal.GetById(paymentId) ?? throw new Exception("Payment not found");
        var merchant = _merchantDal.GetById(payment.MerchantId) ?? throw new Exception("Merchant not found");
        var provider = _resolver.Resolve((PaymentProviderType)merchant.ProviderType);

        var res = await provider.RefundAsync(new RefundRequest
        {
            PaymentId = payment.PaymentId,
            ProviderTransactionId = payment.ProviderTransactionId ?? "", // Payment entity’ne bu alanı ekle
            Amount = amount,
            Currency = payment.Currency
        }, ct);

        _logDal.Insert(new TransactionLog
        {
            PaymentId = paymentId,
            Message = $"Provider:{provider.Type} refund => {(res.Success ? "OK" : res.ErrorMessage)}",
            LogDate = DateTime.Now
        });

        return res;
    }

    public async Task<PaymentResult> CancelAsync(int paymentId, CancellationToken ct = default)
    {
        var payment = _paymentDal.GetById(paymentId) ?? throw new Exception("Payment not found");
        var merchant = _merchantDal.GetById(payment.MerchantId) ?? throw new Exception("Merchant not found");
        var provider = _resolver.Resolve((PaymentProviderType)merchant.ProviderType);

        var res = await provider.CancelAsync(payment.ProviderTransactionId ?? "", ct);
        _logDal.Insert(new TransactionLog
        {
            PaymentId = paymentId,
            Message = $"Provider:{provider.Type} cancel => {res.Status}",
            LogDate = DateTime.Now
        });

        if (res.Success)
        {
            payment.Status = "Canceled";
            _paymentDal.Update(payment);
        }

        return res;
    }
}