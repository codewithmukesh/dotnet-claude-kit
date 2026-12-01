using Microsoft.Extensions.Hosting;

namespace ModularSlices.Modularity.Events;

/// <summary>Polls the outboxes and delivers due events. Runs only in the Worker host.</summary>
internal sealed partial class OutboxWorker(IOutboxDispatcher dispatcher, IOptions<OutboxOptions> options, ILogger<OutboxWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollInterval);
        do
        {
            try
            {
                await dispatcher.DispatchPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // A database blip must not stop delivery for good; the next tick tries again.
                LogRoundFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "An outbox delivery round failed; retrying on the next tick")]
    private static partial void LogRoundFailed(ILogger logger, Exception exception);
}
