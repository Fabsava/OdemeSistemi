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
    private IReceiptRenderer _receipt;
    private readonly IPaymentRoutingDal _routeDal;
    private readonly IInstallmentService _installments;
    private readonly IStatementService _statements;
    private readonly IReminderService _reminders;
    public PaymentManager(
        IPaymentDal paymentDal,
        IMerchantDal merchantDal,
        IPaymentDetailDal detailDal,
        ITransactionLogDal logDal,
        IPaymentProviderResolver resolver,
        IUserDal userDal, IWebhookNotifier webhook, IEmailSender email, IInvoiceDal invoiceDal, IHubContext<PaymentHub> hub, ILedgerService ledger, IReceiptRenderer receipt, IPaymentRoutingDal routeDal, IInstallmentService installments, IStatementService statements, IReminderService reminders) // NEW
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
        this._receipt = receipt;
        _routeDal = routeDal;
        _installments = installments;
        _statements = statements;
        _reminders = reminders;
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

    public async Task<VerifyCallbackResult> VerifyAsync(
    int paymentId,
    IDictionary<string, string> form,
    string? rawBody,
    CancellationToken ct = default)
    {
        const string STATUS_SUCCESS = "Success";
        const string STATUS_FAILED = "Failed";

        var payment = _paymentDal.GetById(paymentId) ?? throw new Exception("Payment not found");
        var merchant = _merchantDal.GetById(payment.MerchantId) ?? throw new Exception("Merchant not found");

        var provider = _resolver.Resolve((PaymentProviderType)merchant.ProviderType);
        var ver = await provider.VerifyCallbackAsync(form, rawBody, ct);

        _logDal.Insert(new TransactionLog
        {
            PaymentId = paymentId,
            Message = $"PayTR verify => {(ver.Verified ? "verified" : "bad-hash")} status:{ver.Status}",
            LogDate = DateTime.Now
        });

        if (!ver.Verified)
            return ver;

        var wasFinal =
            payment.Status.Equals(STATUS_SUCCESS, StringComparison.OrdinalIgnoreCase) ||
            payment.Status.Equals(STATUS_FAILED, StringComparison.OrdinalIgnoreCase);

        bool transitionedToSuccess = false;
        if (!wasFinal)
        {
            // DB'de ilk kez bu statüye geçiyoruz
            payment.Status = ver.Status;

            if (string.Equals(ver.Status, STATUS_SUCCESS, StringComparison.OrdinalIgnoreCase))
                payment.CompletedAt = DateTime.Now;

            if (string.IsNullOrWhiteSpace(payment.ProviderTransactionId) && !string.IsNullOrWhiteSpace(ver.ProviderTransactionId))
                payment.ProviderTransactionId = ver.ProviderTransactionId;

            _paymentDal.Update(payment);

            transitionedToSuccess = string.Equals(ver.Status, STATUS_SUCCESS, StringComparison.OrdinalIgnoreCase);
        }

        if (transitionedToSuccess)
        {
            try
            {
                var u = _userDal.GetById(payment.UserId);
                var userDisplay = !string.IsNullOrWhiteSpace(u?.FullName) ? u!.FullName : u?.Email ?? "müşteri";

                Invoice? invoice = null;
                IEnumerable<InvoiceItem>? items = null;
                try
                {
                    invoice = _invoiceDal.GetList(x => x.PaymentId == payment.PaymentId).FirstOrDefault();

                }
                catch (Exception exFetch)
                {
                    _logDal.Insert(new TransactionLog
                    {
                        PaymentId = payment.PaymentId,
                        Message = "INVOICE FETCH FAIL: " + exFetch.Message,
                        LogDate = DateTime.Now
                    });
                }

                var pdf = _receipt.RenderPaymentReceipt(payment, merchant, u!, invoice, items);

                if (!string.IsNullOrWhiteSpace(u?.Email))
                {
                    var html = $@"
<h3>Ödemeniz Alındı</h3>
<p>Merhaba {System.Net.WebUtility.HtmlEncode(userDisplay)},</p>
<p><b>{payment.Amount:0.00} {payment.Currency}</b> tutarındaki ödemeniz başarıyla tamamlandı.</p>
<p>İşlem No: <b>{payment.PaymentId}</b><br/>
Tarih: {(payment.CompletedAt?.ToString("dd.MM.yyyy HH:mm") ?? "-")}</p>
<p>Makbuzunuzu ekte bulabilirsiniz.</p>
<p>Teşekkürler.</p>";

                    await _email.SendAsync(
                        to: u!.Email!,
                        subject: "Ödeme Makbuzu",
                        htmlBody: html,
                        textBody: "Ödemeniz alınmıştır. Makbuz ektedir.",
                        attachments: new[]
                        {
                        new EmailAttachment($"Makbuz-{payment.PaymentId}.pdf", "application/pdf", pdf)
                        },
                        ct: ct
                    );
                }
                else
                {
                    _logDal.Insert(new TransactionLog
                    {
                        PaymentId = payment.PaymentId,
                        Message = "EMAIL SKIPPED: user email empty",
                        LogDate = DateTime.Now
                    });
                }
            }
            catch (Exception exMail)
            {
                _logDal.Insert(new TransactionLog
                {
                    PaymentId = payment.PaymentId,
                    Message = "EMAIL FAIL: " + exMail.Message,
                    LogDate = DateTime.Now
                });
            }

            try
            {
                await _webhook.NotifyPaymentAsync(payment, ct);
            }
            catch (Exception exWh)
            {
                _logDal.Insert(new TransactionLog
                {
                    PaymentId = payment.PaymentId,
                    Message = "WEBHOOK FAIL: " + exWh.Message,
                    LogDate = DateTime.Now
                });
            }

            var changedIds = new List<int>();
            try
            {
                var invs = _invoiceDal.GetList(x => x.PaymentId == payment.PaymentId);
                foreach (var inv in invs)
                {
                    if (!string.Equals(inv.Status, "Paid", StringComparison.OrdinalIgnoreCase))
                    {
                        inv.Status = "Paid";
                        _invoiceDal.Update(inv);
                        changedIds.Add(inv.InvoiceId);
                    }
                }

                await _ledger.AddPaymentSuccessAsync(payment, ct);
            }
            catch (Exception exInv)
            {
                _logDal.Insert(new TransactionLog
                {
                    PaymentId = payment.PaymentId,
                    Message = "INVOICE/LEDGER FAIL: " + exInv.Message,
                    LogDate = DateTime.Now
                });
            }

            try
            {
                var payer = _userDal.GetById(payment.UserId);

                await _hub.Clients
                    .Group(PaymentHub.MerchantGroup(payment.MerchantId))
                    .SendAsync("PaymentUpdated", new
                    {
                        paymentId = payment.PaymentId,
                        amount = payment.Amount,
                        currency = payment.Currency,
                        userEmail = payer?.Email,
                        completedAt = payment.CompletedAt?.ToString("O"),
                    }, ct);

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
            catch (Exception exHub)
            {
                _logDal.Insert(new TransactionLog
                {
                    PaymentId = payment.PaymentId,
                    Message = "HUB FAIL: " + exHub.Message,
                    LogDate = DateTime.Now
                });
            }

            try
            {
                var route = _routeDal.GetList(r => r.PaymentId == payment.PaymentId).FirstOrDefault();
                if (route?.InstallmentPlanId != null)
                {
                    await _installments.ApplyPaymentAsync(
                        route.InstallmentPlanId.Value,
                        payment.PaymentId,
                        payment.Amount,
                        payment.CompletedAt ?? DateTime.Now,
                        ct);
                }
            }
            catch (Exception exIns)
            {
                _logDal.Insert(new TransactionLog
                {
                    PaymentId = payment.PaymentId,
                    Message = "INSTALLMENT APPLY FAIL: " + exIns.Message,
                    LogDate = DateTime.Now
                });
            }
            try
            {
                var route = _routeDal.GetList(r => r.PaymentId == payment.PaymentId).FirstOrDefault();
                if (route?.StatementId != null)
                {
                    await _statements.MarkPaidAsync(
                        route.StatementId.Value,
                        payment.PaymentId,
                        payment.CompletedAt ?? DateTime.Now,
                        ct);
                }
            }
            catch (Exception exSt)
            {
                _logDal.Insert(new TransactionLog
                {
                    PaymentId = payment.PaymentId,
                    Message = "STATEMENT APPLY FAIL: " + exSt.Message,
                    LogDate = DateTime.Now
                });
            }
            await _reminders.CancelForInvoicesAsync(changedIds, "Invoice paid", ct);
        }
        else if (wasFinal)
        {
            _logDal.Insert(new TransactionLog
            {
                PaymentId = payment.PaymentId,
                Message = $"DUP CALLBACK IGNORED (already final:{payment.Status})",
                LogDate = DateTime.Now
            });
        }
        else
        {
            _logDal.Insert(new TransactionLog
            {
                PaymentId = payment.PaymentId,
                Message = $"NON-SUCCESS VERIFIED status:{payment.Status}",
                LogDate = DateTime.Now
            });
        }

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