using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class RefundRepository : IRefundRepository
    {
        private readonly AppDbContext _context;

        public RefundRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<Refund?> GetByIdAsync(Guid id)
        {
            return await _context.Refunds
                .Include(r => r.Payment)
                    .ThenInclude(payment => payment!.Booking)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        public async Task<IEnumerable<Refund>> GetByPaymentIdAsync(Guid paymentId)
        {
            return await _context.Refunds
                .Where(r => r.PaymentId == paymentId)
                .OrderByDescending(r => r.CreatedAt)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task AddAsync(Refund refund)
        {
            await _context.Refunds.AddAsync(refund);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Refund refund)
        {
            _context.Refunds.Update(refund);
            await _context.SaveChangesAsync();
        }
    }
}
