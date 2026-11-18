using SportManagement.Models;

namespace SportManagement.Services.Interfaces;

// TODO: owned by teammate; implement candidate search, ranking, and recovery-option creation.
public interface IBookingRecoveryService
{
    Task HandleOwnerCancellationAsync(Bookings booking, Guid ownerId, string? reason);
}
