using Microsoft.Extensions.Options;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.BackgroundJobs;

/// <summary>Runs payment, refund, and pending-booking maintenance independently on configured intervals.</summary>
public sealed class BackgroundJobsService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BackgroundJobsOptions _options;
    private readonly ILogger<BackgroundJobsService> _logger;

    /// <summary>Initializes the background jobs with validated options and scoped service access.</summary>
    /// <param name="scopeFactory">Creates a fresh dependency-injection scope for each tick.</param>
    /// <param name="options">The validated background-job configuration.</param>
    /// <param name="logger">The logger used for job progress and failures.</param>
    public BackgroundJobsService(
        IServiceScopeFactory scopeFactory,
        IOptions<BackgroundJobsOptions> options,
        ILogger<BackgroundJobsService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _options.Validate();
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Background jobs are disabled by configuration.");
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(_options.InitialDelaySeconds), stoppingToken);
            await Task.WhenAll(
                RunLoopAsync("PaymentExpiry", _options.PaymentExpiryIntervalSeconds, RunPaymentExpiryAsync, stoppingToken),
                RunLoopAsync("RefundReconciliation", _options.RefundReconciliationIntervalSeconds, RunRefundReconciliationAsync, stoppingToken),
                RunLoopAsync("BookingExpiry", _options.BookingExpiryIntervalSeconds, RunBookingExpiryAsync, stoppingToken),
                RunLoopAsync("RecoveryExpiry", _options.RecoveryExpiryIntervalSeconds, RunRecoveryExpiryAsync, stoppingToken),
                RunLoopAsync("HoldExpiry", _options.HoldExpiryIntervalSeconds, RunHoldExpiryAsync, stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunLoopAsync(
        string jobName,
        int intervalSeconds,
        Func<IServiceScope, CancellationToken, Task<int>> runJobAsync,
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var count = await runJobAsync(scope, stoppingToken);
                if (count > 0)
                    _logger.LogInformation("Background job {JobName} completed; changed count {Count}.", jobName, count);
                else
                    _logger.LogDebug("Background job {JobName} completed; changed count {Count}.", jobName, count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Background job {JobName} tick failed; the loop will continue.", jobName);
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private Task<int> RunPaymentExpiryAsync(IServiceScope scope, CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        return scope.ServiceProvider.GetRequiredService<IPaymentService>().ExpirePendingAsync();
    }

    private Task<int> RunRefundReconciliationAsync(IServiceScope scope, CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        return scope.ServiceProvider.GetRequiredService<IRefundService>().ReconcileProcessingAsync();
    }

    private Task<int> RunBookingExpiryAsync(IServiceScope scope, CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        return scope.ServiceProvider.GetRequiredService<IBookingService>().ExpireUnpaidPendingAsync();
    }

    // ADDED: Figure 28; ExpiresAt is the booking start in local time, so the job compares it with DateTime.Now.
    private async Task<int> RunRecoveryExpiryAsync(IServiceScope scope, CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        // ASSUMPTION: The service logs how many offers it expired, so the loop reports 0 here.
        await scope.ServiceProvider.GetRequiredService<IBookingRecoveryService>().ExpireRecoveriesAsync(DateTime.Now);
        return 0;
    }

    // ADDED: Figure 28 releases expired slot holds; HoldSlots.ExpiresAt is stored in UTC, so the job compares it with DateTime.UtcNow.
    private async Task<int> RunHoldExpiryAsync(IServiceScope scope, CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        // ASSUMPTION: Availability checks already ignore expired holds; this job only keeps the stored status accurate.
        await scope.ServiceProvider.GetRequiredService<IHoldSlotService>().ReleaseExpiredAsync(DateTime.UtcNow);
        return 0;
    }
}
