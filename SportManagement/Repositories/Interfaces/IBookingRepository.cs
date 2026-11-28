using SportManagement.Models;

namespace SportManagement.Repositories.Interfaces
{
    public interface IBookingRepository
    {
        Task<Bookings?> GetByIdAsync(Guid id);
        Task<Bookings?> GetByIdWithBookingSlotsNoTrackingAsync(Guid id);
        Task<(IEnumerable<Bookings> Items, int TotalCount)> GetByUserIdAsync(Guid userId, int pageNumber, int pageSize);
        Task<IEnumerable<Bookings>> GetByFieldAndDateAsync(Guid fieldId, DateOnly bookingDate, IEnumerable<BookingStatus> statuses);
        Task<IEnumerable<Bookings>> GetUpcomingConfirmedByFieldAsync(Guid fieldId, DateOnly fromDate);
        Task<(IEnumerable<Bookings> Items, int TotalCount)> GetAllAsync(int pageNumber, int pageSize);
        Task AddAsync(Bookings booking);
        Task UpdateAsync(Bookings booking);
        Task DeleteAsync(Guid id);
        Task<List<Bookings>> GetUpcomingConfirmedWithDetailsAsync(Guid fieldId, DateTime now);
        Task<bool> HasUpcomingConfirmedBookingsByUserAsync(Guid userId, DateTime now);
    }
}
