using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IPaymentRepository
    {
        Task<Payments?> GetByIdAsync(Guid id);
        Task<IEnumerable<Payments>> GetByBookingIdAsync(Guid bookingId);
        Task<IEnumerable<Payments>> GetByBookingIdAndStatusAsync(Guid bookingId, PaymentStatus status);
        Task<IEnumerable<Payments>> GetByStatusAsync(PaymentStatus status);
        Task AddAsync(Payments payment);
        Task UpdateAsync(Payments payment);
    }
}
