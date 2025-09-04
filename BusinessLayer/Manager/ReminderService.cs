using BusinessLayer.Services;
using DataAccessLayer.Abstract;
using EntityLayer.Entity;
using Microsoft.Extensions.Logging;

namespace BusinessLayer.Manager;

public class ReminderService : IReminderService
{
    private readonly IReminderTaskDal _reminders;
    private readonly IInvoiceDal _invoices;
    private readonly IUserDal _users;
    private readonly IMerchantDal _merchants;
    private readonly IEmailSender _email;
    private readonly ISmsSender _sms;
    private readonly IWhatsAppSender _wa;
    private readonly ILogger<ReminderService> _log;

    public ReminderService(
        IReminderTaskDal reminders,
        IInvoiceDal invoices,
        IUserDal users,
        IMerchantDal merchants,
        IEmailSender email,
        ISmsSender sms,
        IWhatsAppSender wa,
        ILogger<ReminderService> log)
    {
        _reminders = reminders;
        _invoices = invoices;
        _users = users;
        _merchants = merchants;
        _email = email;
        _sms = sms;
        _wa = wa;
        _log = log;
    }

    public async Task EnsureScheduledForInvoiceAsync(Invoice inv, CancellationToken ct = default)
    {
        if (inv.DueDate == null) return;
        if (string.Equals(inv.Status, "Paid", StringComparison.OrdinalIgnoreCase)) return;

        var existing = _reminders.GetPlannedForInvoice(inv.InvoiceId);
        if (existing.Any()) return;

        var due = inv.DueDate.Value;
        var plan = new List<ReminderTask>
        {
            new ReminderTask{ InvoiceId=inv.InvoiceId, MerchantId=inv.MerchantId, UserId=inv.UserId, Channel="Email",    Stage="VadeMinus3", PlannedAt=due.AddDays(-3) },
            new ReminderTask{ InvoiceId=inv.InvoiceId, MerchantId=inv.MerchantId, UserId=inv.UserId, Channel="Sms",      Stage="VadeDay",    PlannedAt=new DateTime(due.Year, due.Month, due.Day, 9,0,0) },
            new ReminderTask{ InvoiceId=inv.InvoiceId, MerchantId=inv.MerchantId, UserId=inv.UserId, Channel="WhatsApp", Stage="Plus3",      PlannedAt=due.AddDays(3) },
            new ReminderTask{ InvoiceId=inv.InvoiceId, MerchantId=inv.MerchantId, UserId=inv.UserId, Channel="Email",    Stage="Plus10",     PlannedAt=due.AddDays(10) },
        };

        var now = DateTime.Now;
        foreach (var p in plan)
            if (p.PlannedAt < now) p.PlannedAt = now.AddMinutes(1);

        _reminders.BulkInsert(plan);
    }

    public async Task<int> EnsureScheduledForOpenInvoicesAsync(CancellationToken ct = default)
    {
        var open = _invoices.GetList(i => i.Status != "Paid" && i.DueDate != null);
        int cnt = 0;
        foreach (var inv in open)
        {
            await EnsureScheduledForInvoiceAsync(inv, ct);
            cnt++;
        }
        return cnt;
    }

    public async Task CancelForInvoicesAsync(IEnumerable<int> invoiceIds, string reason, CancellationToken ct = default)
    {
        var list = invoiceIds?.ToList() ?? new();
        if (!list.Any()) return;

        foreach (var invId in list)
        {
            var tasks = _reminders.GetPlannedForInvoice(invId);
            foreach (var t in tasks)
            {
                t.Status = "Canceled";
                t.Error = reason;
            }
            if (tasks.Any()) _reminders.BulkUpdate(tasks);
        }
    }

    public async Task<int> ProcessDueAsync(DateTime now, CancellationToken ct = default)
    {
        int processed = 0;
        var due = _reminders.GetDue(now, take: 100);

        foreach (var task in due)
        {
            try
            {
                var inv = _invoices.GetById(task.InvoiceId);
                if (inv == null || string.Equals(inv.Status, "Paid", StringComparison.OrdinalIgnoreCase))
                {
                    task.Status = "Canceled";
                    task.Error = "Invoice paid or missing";
                    _reminders.Update(task);
                    continue;
                }

                var user = _users.GetById(task.UserId);
                var mer = _merchants.GetById(task.MerchantId);

                var msg = BuildMessage(task.Stage, inv, mer, user);

                switch (task.Channel.ToLowerInvariant())
                {
                    case "email":
                        if (string.IsNullOrWhiteSpace(user?.Email))
                            throw new Exception("User has no email");
                        await _email.SendAsync(
                            to: user!.Email!,
                            subject: msg.Subject,        // <-- SUBJECT BURADAN
                            htmlBody: msg.Html,
                            textBody: msg.Text,
                            attachments: null,
                            ct: ct
                        );
                        break;

                    case "sms":
                        if (string.IsNullOrWhiteSpace(user?.PhoneNumber))
                            throw new Exception("User has no phone");
                        await _sms.SendAsync(ToE164(user!.PhoneNumber!), msg.Text, ct);
                        break;

                    case "whatsapp":
                        if (string.IsNullOrWhiteSpace(user?.PhoneNumber))
                            throw new Exception("User has no phone");
                        await _wa.SendAsync(ToE164(user!.PhoneNumber!), msg.Text, ct);
                        break;

                    default:
                        throw new Exception("Unknown channel: " + task.Channel);
                }

                task.Status = "Sent";
                task.SentAt = DateTime.Now;
                _reminders.Update(task);
                processed++;
            }
            catch (Exception ex)
            {
                task.Status = "Failed";
                task.Error = ex.Message;
                _reminders.Update(task);
                _log.LogError(ex, "Reminder send failed. TaskId={TaskId}", task.ReminderTaskId);
            }
        }

        return processed;
    }

    // ==== Yardımcılar ====

    private static string ToE164(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("0")) digits = digits.Substring(1);
        if (!digits.StartsWith("90")) digits = "90" + digits;
        return "+" + digits;
    }

    private static (string Subject, string Html, string Text) BuildMessage(string stage, Invoice inv, Merchant mer, ApplicationUser? user)
    {
        var title = mer.MerchantName ?? "Firma";
        var dueStr = inv.DueDate?.ToString("dd.MM.yyyy") ?? "-";
        var amount = inv.Total;                           // <-- Invoice.Total kullan
        var currency = inv.Currency ?? "TL";
        var amtStr = amount.ToString("0.00") + " " + currency;

        string subject;
        string body = $"Sayın {user?.FullName ?? user?.Email ?? "müşteri"},\n" +
                      $"{title} için #{inv.InvoiceId} nolu {amtStr} tutarlı faturanızın vadesi {dueStr}.\n";

        switch (stage)
        {
            case "VadeMinus3":
                subject = $"Hatırlatma: Fatura vadesi yaklaşıyor ({dueStr})";
                body += "Vade tarihinden 3 gün önce bilgilendirme amaçlıdır.";
                break;
            case "VadeDay":
                subject = $"Bugün vade günü — ödeme hatırlatma";
                body += "Bugün vade günüdür.";
                break;
            case "Plus3":
                subject = $"Ödeme gecikmesi — 3. gün bilgilendirme";
                body += "Vade sonrası 3. gündesiniz. Lütfen ödemenizi tamamlayın.";
                break;
            case "Plus10":
                subject = $"Son uyarı — {title}";
                body += "Vade sonrası 10. gündesiniz. Bu son uyarıdır.";
                break;
            default:
                subject = "Ödeme hatırlatma";
                break;
        }

        var html = $"<p>{body.Replace("\n", "<br/>")}</p>";
        return (subject, html, body);
    }
}