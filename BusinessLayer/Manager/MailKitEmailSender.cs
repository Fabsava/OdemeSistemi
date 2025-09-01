using BusinessLayer.Services;
using Microsoft.Extensions.Options;
using System.Net.Mail;
using MailKit.Security;
using MimeKit;

namespace BusinessLayer.Manager;

public class MailKitEmailSender : IEmailSender
{
    private readonly SmtpOptions _opt;
    public MailKitEmailSender(IOptions<SmtpOptions> opt) => _opt = opt.Value;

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