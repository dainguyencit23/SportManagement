using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class PaymentExpirationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PaymentExpirationBackgroundService> _logger;

    // Đánh dấu các thanh toán Pending quá 30 phút là hết hạn, rồi hủy booking Pending liên quan. Nếu không có file này, người dùng bấm thanh toán rồi bỏ dở sẽ để booking treo vô hạn.
    public PaymentExpirationBackgroundService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<PaymentExpirationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = Math.Max(5, _configuration.GetValue<int?>("BackgroundJobs:PaymentExpirationIntervalSeconds") ?? 60);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var clock = scope.ServiceProvider.GetRequiredService<IClock>();
                await scope.ServiceProvider.GetRequiredService<IPaymentService>().MarkExpiredPaymentsAsync(clock.UtcNow);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Payment expiration job failed.");
            }
        }
    }
}
