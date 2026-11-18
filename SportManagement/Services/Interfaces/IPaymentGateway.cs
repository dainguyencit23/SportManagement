namespace SportManagement.Services.Interfaces;

public interface IPaymentGateway
{
    bool ShouldFailPayments { get; }
    Task<bool> RefundAsync(Guid paymentId, decimal amount, CancellationToken cancellationToken = default);
}
