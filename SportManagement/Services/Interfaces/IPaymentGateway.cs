using SportManagement.DTOs.Payments.Gateway;
using SportManagement.Services.Exceptions;
namespace SportManagement.Services.Interfaces;

public interface IPaymentGateway
{
    Task<GatewayPaymentResult> CreatePaymentAsync(GatewayPaymentRequest request);
    Task<GatewayCallbackResult> VerifyCallbackAsync(IReadOnlyDictionary<string, string> parameters);
    Task<GatewayTransactionResult> QueryAsync(GatewayQueryRequest request);
    Task<GatewayRefundResult> QueryRefundAsync(GatewayRefundQueryRequest request);
    Task<GatewayRefundResult> RefundAsync(GatewayRefundRequest request);
}
