using BusinessLayer.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Workers
{
    public class ReminderWorker : BackgroundService
    {
        private readonly ILogger<ReminderWorker> _log;
        private readonly IServiceScopeFactory _scopeFactory;

        public ReminderWorker(ILogger<ReminderWorker> log, IServiceScopeFactory scopeFactory)
        {
            _log = log;
            _scopeFactory = scopeFactory;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _log.LogInformation("ReminderWorker started.");

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var reminders = scope.ServiceProvider.GetRequiredService<IReminderService>();
                await reminders.EnsureScheduledForOpenInvoicesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "EnsureScheduledForOpenInvoices failed");
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var reminders = scope.ServiceProvider.GetRequiredService<IReminderService>();
                    var n = await reminders.ProcessDueAsync(DateTime.Now, stoppingToken);
                    if (n > 0) _log.LogInformation("Reminders processed: {Count}", n);
                }
                catch (Exception ex)
                {
                    _log.LogError(ex, "Reminder cycle failed");
                }

                await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken);
            }
        }
    }
}
