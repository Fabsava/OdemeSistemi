namespace BusinessLayer.Services;

public interface IWhatsAppSender
{
    Task SendAsync(string toPhoneE164, string message, CancellationToken ct = default);
}