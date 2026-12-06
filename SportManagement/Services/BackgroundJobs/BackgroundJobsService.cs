using Microsoft.Extensions.Options;
using SportManagement.Services.Interfaces;
using SportManagement.Extensions;

namespace SportManagement.Services.BackgroundJobs;

public sealed class BackgroundJobsService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BackgroundJobsOptions _options;
    private readonly ILogger<BackgroundJobsService> _logger;
    public BackgroundJobsService(IServiceScopeFactory scopeFactory, IOptions<BackgroundJobsOptions> options, ILogger<BackgroundJobsService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _options.Validate();
        _logger = logger;
    }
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
            await Task.WhenAll(RunLoopAsync("PaymentExpiry", _options.PaymentExpiryIntervalSeconds, RunPaymentExpiryAsync, stoppingToken), RunLoopAsync("RefundReconciliation", _options.RefundReconciliationIntervalSeconds, RunRefundReconciliationAsync, stoppingToken), RunLoopAsync("BookingExpiry", _options.BookingExpiryIntervalSeconds, RunBookingExpiryAsync, stoppingToken), RunLoopAsync("RecoveryExpiry", _options.RecoveryExpiryIntervalSeconds, RunRecoveryExpiryAsync, stoppingToken), RunLoopAsync("HoldExpiry", _options.HoldExpiryIntervalSeconds, RunHoldExpiryAsync, stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunLoopAsync(string jobName, int intervalSeconds, Func<IServiceScope, CancellationToken, Task<int>> runJobAsync, CancellationToken stoppingToken)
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
        return ReconcileRecoveryPaymentsAsync(scope);
    }

    private async Task<int> ReconcileRecoveryPaymentsAsync(IServiceScope scope)
    {
        var expired = await scope.ServiceProvider.GetRequiredService<IPaymentService>().ExpirePendingAsync();
        var options = scope.ServiceProvider.GetRequiredService<IRecoveryOptionService>();
        var recoveries = scope.ServiceProvider.GetRequiredService<IBookingRecoveryService>();
        var reconciled = await options.ReconcileRecoveryPaymentsAsync();
        var recoveryExpired = await recoveries.ExpireOverdueRecoveriesAsync();
        var refundsRetried = await recoveries.RetryPendingRefundsAsync();
        return expired + reconciled + recoveryExpired + refundsRetried;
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

    private async Task<int> RunRecoveryExpiryAsync(IServiceScope scope, CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        await scope.ServiceProvider.GetRequiredService<IBookingRecoveryService>().ExpireRecoveriesAsync(AppTime.Now);
        return 0;
    }

    private async Task<int> RunHoldExpiryAsync(IServiceScope scope, CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        await scope.ServiceProvider.GetRequiredService<IHoldSlotService>().ReleaseExpiredAsync(DateTime.UtcNow);
        return 0;
    }
}
