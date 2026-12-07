using SportManagement.DTOs.BookingServices.Responses;
namespace SportManagement.Services.Interfaces
{
    public interface IBookingExtraService
    {
        Task<IEnumerable<BookingServiceDto>> GetByBookingIdAsync(Guid bookingId);
        Task AddServiceAsync(Guid bookingId, Guid serviceId, int quantity);
        Task UpdateQuantityAsync(Guid bookingServiceId, int quantity);
        Task RemoveServiceAsync(Guid bookingServiceId);
        Task ValidateServicesAsync(IEnumerable<Guid> serviceIds);
        Task<decimal> CalculateTotalAsync(Guid bookingId);
    }
}
