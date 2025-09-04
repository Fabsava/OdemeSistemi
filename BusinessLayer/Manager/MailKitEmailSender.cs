using BusinessLayer.Services;
using Microsoft.Extensions.Options;
using System.Net.Mail;
using System.Text.RegularExpressions;
using MailKit.Security;
using MimeKit;

namespace BusinessLayer.Manager;

public class MailKitEmailSender : IEmailSender
{
    private readonly SmtpOptions _opt;
    public MailKitEmailSender(Microsoft.Extensions.Options.IOptions<SmtpOptions> opt) => _opt = opt.Value;

    public async Task SendAsync(
        string to,
        string subject,
        string htmlBody,
        string? textBody,
        IEnumerable<EmailAttachment>? attachments,
        CancellationToken ct = default)
    {
        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress(_opt.FromName ?? _opt.User, _opt.FromEmail ?? _opt.User));
        msg.To.Add(MailboxAddress.Parse(to));
        msg.Subject = subject;

        var builder = new BodyBuilder
        {
            HtmlBody = htmlBody,
            TextBody = textBody ?? StripHtml(htmlBody)
        };

        if (attachments != null)
        {
            foreach (var a in attachments)
                builder.Attachments.Add(a.FileName, a.Content, ContentType.Parse(a.ContentType));
        }

        msg.Body = builder.ToMessageBody();

        // >>> Tam nitelikli sınıf adı:
        using var client = new MailKit.Net.Smtp.SmtpClient();
        var secure = _opt.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable;

        await client.ConnectAsync(_opt.Host, _opt.Port, secure, ct);
        if (!string.IsNullOrEmpty(_opt.User))
            await client.AuthenticateAsync(_opt.User, _opt.Pass, ct);

        await client.SendAsync(msg, ct);
        await client.DisconnectAsync(true, ct);
    }

    private static string StripHtml(string html)
    {
        var text = Regex.Replace(html ?? "", "<[^>]+>", " ");
        text = Regex.Replace(text, @"\\s+", " ").Trim();
        return text;
    }
    public async Task SendAsync(string to, string subject, string htmlBody, string? textBody = null, CancellationToken ct = default)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_opt.FromName, _opt.FromEmail));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;

        var body = new BodyBuilder { HtmlBody = htmlBody, TextBody = textBody ?? "" };
        message.Body = body.ToMessageBody();

        // DİKKAT: Tam nitelikli isim -> MailKit.Net.Smtp.SmtpClient
        using var client = new MailKit.Net.Smtp.SmtpClient();
        await client.ConnectAsync(
            _opt.Host,
            _opt.Port,
            _opt.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls,
            ct
        );
        if (!string.IsNullOrEmpty(_opt.User))
            await client.AuthenticateAsync(_opt.User, _opt.Pass, ct);

        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);
    }
}