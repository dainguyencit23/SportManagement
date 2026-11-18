using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

// TODO: replace with the configured external payment provider integration.
// Cổng thanh toán giả lập để chạy khi chưa có cổng thật (VNPay, MoMo...).
 // Nó thực hiện hai việc: xử lý thanh toán và hoàn tiền,
 // kết quả thành công hay thất bại tùy hai công tắc PaymentShouldFail và RefundShouldFail trong appsettings.json
public sealed class SandboxPaymentGateway : IPaymentGateway
{
    public SandboxPaymentGateway(IConfiguration configuration)
    {
        ShouldFailPayments = configuration.GetValue<bool>("Payment:Sandbox:PaymentShouldFail");
        _refundShouldFail = configuration.GetValue<bool>("Payment:Sandbox:RefundShouldFail");
    }

    private readonly bool _refundShouldFail;
    public bool ShouldFailPayments { get; }

    public Task<bool> RefundAsync(Guid paymentId, decimal amount, CancellationToken cancellationToken = default) =>
        Task.FromResult(!_refundShouldFail);
}
