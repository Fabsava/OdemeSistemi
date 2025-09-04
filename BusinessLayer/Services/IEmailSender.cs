namespace BusinessLayer.Services;
public record EmailAttachment(string FileName, string ContentType, byte[] Content);
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, string? textBody = null, CancellationToken ct = default);
    Task SendAsync(string to, string subject, string htmlBody, string? textBody, IEnumerable<EmailAttachment>? attachments, CancellationToken ct = default);
}