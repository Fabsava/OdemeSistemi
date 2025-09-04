using BusinessLayer.Services;
using Microsoft.Extensions.Logging;

namespace BusinessLayer.Manager;

public class NullWhatsAppSender : IWhatsAppSender
{
    private readonly ILogger<NullWhatsAppSender> _log;
    public NullWhatsAppSender(ILogger<NullWhatsAppSender> log) { _log = log; }
    public Task SendAsync(string to, string message, CancellationToken ct = default)
    {
        _log.LogInformation("WA -> {To}: {Msg}", to, message);
        return Task.CompletedTask;
    }
}