/*
 * Represents transport or infrastructure failures between the payment flow and a gateway.
 * It is thrown by the adapter instead of business outcomes such as a declined or expired payment.
 * The mock does not throw it for simulated outcomes; a future sandbox adapter uses it for real transport failures.
 * The future VNPay sandbox adapter can reuse this exception without changing PaymentService.
 */
namespace SportManagement.Services.Exceptions;

/// <summary>Signals that the payment gateway could not be reached or its response could not be obtained.</summary>
public sealed class PaymentGatewayUnavailableException : Exception
{
    /// <summary>Creates an infrastructure-failure exception with a message for the caller.</summary>
    /// <param name="message">A safe description of the gateway availability failure; it must not contain secrets.</param>
    public PaymentGatewayUnavailableException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an infrastructure-failure exception with a message and underlying transport exception.</summary>
    /// <param name="message">A safe description of the gateway availability failure; it must not contain secrets.</param>
    /// <param name="innerException">The underlying network, timeout, or transport failure.</param>
    public PaymentGatewayUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
