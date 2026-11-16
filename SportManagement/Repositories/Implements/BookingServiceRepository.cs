using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;

namespace SportManagement.Repositories.Implements
{
    public class BookingServiceRepository : IBookingServiceRepository
    {
        private readonly AppDbContext _context;

        public BookingServiceRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<BookingServices>> GetByBookingIdAsync(Guid bookingId)
        {
            return await _context.BookingServices
                .Where(bs => bs.BookingId == bookingId)
                .Include(bs => bs.Service)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<BookingServices?> GetByIdAsync(Guid id)
        {
            return await _context.BookingServices
                .Include(bs => bs.Service)
                .FirstOrDefaultAsync(bs => bs.Id == id);
        }

        public async Task AddAsync(BookingServices bookingService)
        {
            await _context.BookingServices.AddAsync(bookingService);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(BookingServices bookingService)
        {
            _context.BookingServices.Update(bookingService);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var bookingService = await _context.BookingServices.FirstOrDefaultAsync(bs => bs.Id == id);
            if (bookingService == null)
                return;

            _context.BookingServices.Remove(bookingService);
            await _context.SaveChangesAsync();
        }
    }
}
