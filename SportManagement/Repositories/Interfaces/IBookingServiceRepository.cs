using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IBookingServiceRepository
    {
        Task<IEnumerable<BookingServices>> GetByBookingIdAsync(Guid bookingId);
        Task<BookingServices?> GetByIdAsync(Guid id);
        Task AddAsync(BookingServices bookingService);
        Task UpdateAsync(BookingServices bookingService);
        Task DeleteAsync(Guid id);
    }
}
