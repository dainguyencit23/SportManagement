using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class HoldSlotExpirationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<HoldSlotExpirationBackgroundService> _logger;

    //Chuyển các giữ chỗ quá hạn (10 phút) sang Expired, nhờ đó người khác đặt được slot đó. Nếu không có file này, người dùng giữ chỗ rồi bỏ đi thì slot sẽ bị khóa mãi.
    public HoldSlotExpirationBackgroundService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<HoldSlotExpirationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = Math.Max(5, _configuration.GetValue<int?>("BackgroundJobs:HoldSlotReleaseIntervalSeconds") ?? 60);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(seconds));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var clock = scope.ServiceProvider.GetRequiredService<IClock>();
                await scope.ServiceProvider.GetRequiredService<IHoldSlotService>().ReleaseExpiredAsync(clock.UtcNow);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Hold-slot expiration job failed.");
            }
        }
    }
}
