using Solo_Mate_backend.Interfaces.Services.Notifications;
using Solo_Mate_backend.Services.Notifications.Policies;

namespace Solo_Mate_backend.BackgroundServices;

/// <summary>
/// Notification delivery worker (Task 07 sections 07 and 17). Each cycle turns due
/// outbox events into inbox records, sends due push attempts (only when an approved
/// provider is configured) and, every 60 seconds, recovers expired Sending leases.
/// Registered only when Notifications:Worker:Enabled is true.
/// </summary>
public sealed class NotificationWorker(
    IServiceScopeFactory scopes,
    NotificationWorkerOptions options,
    TimeProvider clock,
    ILogger<NotificationWorker> logger) : BackgroundService
{
    private DateTimeOffset _nextRecovery = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.PollInterval);
        do
        {
            try
            {
                await RunCycleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                // No payloads, tokens or personal data in logs.
                logger.LogWarning("Notification worker cycle failed: {Error}", exception.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task<(int Events, int Attempts, int Recovered)> RunCycleAsync(CancellationToken cancellationToken)
    {
        int events, attempts, recovered = 0;
        await using (var scope = scopes.CreateAsyncScope())
            events = await scope.ServiceProvider.GetRequiredService<INotificationEventService>()
                .ProcessDueEventsAsync(options.BatchSize, cancellationToken);

        var now = clock.GetUtcNow();
        if (now >= _nextRecovery)
        {
            await using var scope = scopes.CreateAsyncScope();
            recovered = await scope.ServiceProvider.GetRequiredService<INotificationDeliveryService>()
                .RecoverExpiredLeasesAsync(cancellationToken);
            _nextRecovery = now.AddSeconds(NotificationLeasePolicy.RecoveryIntervalSeconds);
        }

        await using (var scope = scopes.CreateAsyncScope())
            attempts = await scope.ServiceProvider.GetRequiredService<INotificationDeliveryService>()
                .ProcessDueAttemptsAsync(options.BatchSize, cancellationToken);
        return (events, attempts, recovered);
    }
}

public sealed record NotificationWorkerOptions(TimeSpan PollInterval, int BatchSize);
