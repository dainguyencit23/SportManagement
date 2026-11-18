using SportManagement.DTOs.BookingServices.Responses;
using SportManagement.Exceptions;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class BookingExtraService : IBookingExtraService
{
    private readonly IBookingServiceRepository _bookingServices;
    private readonly IServiceRepository _services;

    public BookingExtraService(IBookingServiceRepository bookingServices, IServiceRepository services)
    {
        _bookingServices = bookingServices;
        _services = services;
    }

    // Implements Figure 21: load booking extras.
    public async Task<IEnumerable<BookingServiceDto>> GetByBookingIdAsync(Guid bookingId)
    {
        var rows = await _bookingServices.GetByBookingIdAsync(bookingId);
        return rows.Select(x => new BookingServiceDto { Id = x.Id, BookingId = x.BookingId, ServiceId = x.ServiceId, ServiceName = x.Service?.ServiceName ?? string.Empty, Quantity = x.Quantity, Price = x.Price });
    }

    // Implements Figure 21 and Figure 34: add an active service and snapshot its price.
    public async Task AddServiceAsync(Guid bookingId, Guid serviceId, int quantity)
    {
        if (quantity <= 0) throw new ServiceValidationException("Service quantity must be greater than zero.");
        var service = await _services.GetByIdAsync(serviceId) ?? throw new ServiceNotFoundException("Service was not found.");
        if (service.Status != ServiceStatus.Active) throw new ServiceConflictException("Only active services can be added.");
        var existing = (await _bookingServices.GetByBookingIdAsync(bookingId)).FirstOrDefault(x => x.ServiceId == serviceId);
        if (existing is not null)
        {
            // ASSUMPTION: adding an existing service increases its quantity.
            existing.Quantity += quantity;
            await _bookingServices.UpdateAsync(existing);
            return;
        }
        await _bookingServices.AddAsync(new BookingServices { BookingId = bookingId, ServiceId = serviceId, Quantity = quantity, Price = service.Price });
    }

    // Implements Figure 34: update a booking-service line quantity.
    public async Task UpdateQuantityAsync(Guid bookingServiceId, int quantity)
    {
        if (quantity <= 0) throw new ServiceValidationException("Service quantity must be greater than zero.");
        var row = await _bookingServices.GetByIdAsync(bookingServiceId) ?? throw new ServiceNotFoundException("Booking service was not found.");
        row.Quantity = quantity;
        await _bookingServices.UpdateAsync(row);
    }

    // Implements Figure 34: remove a booking-service line.
    public async Task RemoveServiceAsync(Guid bookingServiceId)
    {
        if (await _bookingServices.GetByIdAsync(bookingServiceId) is not null) await _bookingServices.DeleteAsync(bookingServiceId);
    }

    // Implements Figure 21 and Figure 34: all requested services must exist and be active.
    public async Task ValidateServicesAsync(IEnumerable<Guid> serviceIds)
    {
        foreach (var id in serviceIds?.Distinct() ?? Enumerable.Empty<Guid>())
        {
            var service = await _services.GetByIdAsync(id) ?? throw new ServiceNotFoundException("Service was not found.");
            if (service.Status != ServiceStatus.Active) throw new ServiceConflictException("Only active services can be added.");
        }
    }

    // Implements Figure 21: calculate quantity multiplied by the snapshotted unit price.
    public async Task<decimal> CalculateTotalAsync(Guid bookingId)
    {
        var rows = await _bookingServices.GetByBookingIdAsync(bookingId);
        return rows.Sum(x => (decimal)x.Price * x.Quantity);
    }
}
