namespace EvoPdp.Worker;

/// <summary>
/// Background host for the Outbox, alerts, exports and monthly snapshots (phases 5–6).
/// Phase 1 only keeps the process alive and reports a heartbeat.
/// </summary>
public sealed partial class Worker(ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            LogHeartbeat(logger, DateTimeOffset.UtcNow);
            await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Worker activo {AtUtc}")]
    private static partial void LogHeartbeat(ILogger logger, DateTimeOffset atUtc);
}
