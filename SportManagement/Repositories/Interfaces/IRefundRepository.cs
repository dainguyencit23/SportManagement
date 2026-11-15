using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IRefundRepository
    {
        Task<Refund?> GetByIdAsync(Guid id);
        Task<IEnumerable<Refund>> GetByPaymentIdAsync(Guid paymentId);
        Task AddAsync(Refund refund);
        Task UpdateAsync(Refund refund);
    }
}
