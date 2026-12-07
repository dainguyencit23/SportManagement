using SportManagement.DTOs.Payments.Gateway;
using SportManagement.Services.Interfaces;
namespace SportManagement.Services.Implements;

public sealed class UnavailablePaymentGateway : IPaymentGateway
{
    private const string UnavailableMessage = "No production payment gateway is configured; payments are unavailable in this environment.";
    public UnavailablePaymentGateway()
    {
    }

    public Task<GatewayPaymentResult> CreatePaymentAsync(GatewayPaymentRequest request)
    {
        throw CreateUnavailableException();
    }

    public Task<GatewayCallbackResult> VerifyCallbackAsync(IReadOnlyDictionary<string, string> parameters)
    {
        throw CreateUnavailableException();
    }

    public Task<GatewayTransactionResult> QueryAsync(GatewayQueryRequest request)
    {
        throw CreateUnavailableException();
    }

    public Task<GatewayRefundResult> QueryRefundAsync(GatewayRefundQueryRequest request)
    {
        throw CreateUnavailableException();
    }

    public Task<GatewayRefundResult> RefundAsync(GatewayRefundRequest request)
    {
        throw CreateUnavailableException();
    }

    private static InvalidOperationException CreateUnavailableException()
    {
        return new InvalidOperationException(UnavailableMessage);
    }
}
