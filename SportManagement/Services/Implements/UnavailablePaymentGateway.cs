using SportManagement.DTOs.Payments.Gateway;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

/// <summary>Rejects payment gateway operations when no production gateway is configured.</summary>
public sealed class UnavailablePaymentGateway : IPaymentGateway
{
    private const string UnavailableMessage = "No production payment gateway is configured; payments are unavailable in this environment.";

    /// <summary>Initializes an unavailable payment gateway adapter.</summary>
    public UnavailablePaymentGateway()
    {
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No production payment gateway is configured.</exception>
    public Task<GatewayPaymentResult> CreatePaymentAsync(GatewayPaymentRequest request)
    {
        throw CreateUnavailableException();
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No production payment gateway is configured.</exception>
    public Task<GatewayCallbackResult> VerifyCallbackAsync(IReadOnlyDictionary<string, string> parameters)
    {
        throw CreateUnavailableException();
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No production payment gateway is configured.</exception>
    public Task<GatewayTransactionResult> QueryAsync(GatewayQueryRequest request)
    {
        throw CreateUnavailableException();
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No production payment gateway is configured.</exception>
    public Task<GatewayRefundResult> QueryRefundAsync(GatewayRefundQueryRequest request)
    {
        throw CreateUnavailableException();
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No production payment gateway is configured.</exception>
    public Task<GatewayRefundResult> RefundAsync(GatewayRefundRequest request)
    {
        throw CreateUnavailableException();
    }

    private static InvalidOperationException CreateUnavailableException()
    {
        return new InvalidOperationException(UnavailableMessage);
    }
}
