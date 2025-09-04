using BusinessLayer.Services;
using Microsoft.Extensions.Logging;

namespace BusinessLayer.Manager;

public class NullSmsSender : ISmsSender
{
    private readonly ILogger<NullSmsSender> _log;
    public NullSmsSender(ILogger<NullSmsSender> log) { _log = log; }
    public Task SendAsync(string to, string message, CancellationToken ct = default)
    {
        _log.LogInformation("SMS -> {To}: {Msg}", to, message);
        return Task.CompletedTask;
    }
}