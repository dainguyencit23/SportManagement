using SportManagement.DTOs.HoldSlots.Requests;
using SportManagement.DTOs.HoldSlots.Responses;
using SportManagement.Exceptions;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;

public sealed class HoldSlotService : IHoldSlotService
{
    // ASSUMPTION: holds last ten minutes because no hold-duration setting exists in the project.
    private const int HoldDurationMinutes = 10;
    private readonly IHoldSlotRepository _holds;
    private readonly IAvailabilityService _availability;
    private readonly IClock _clock;
    private readonly IUnitOfWork _unitOfWork;

    public HoldSlotService(IHoldSlotRepository holds, IAvailabilityService availability, IClock clock, IUnitOfWork unitOfWork)
    {
        _holds = holds;
        _availability = availability;
        _clock = clock;
        _unitOfWork = unitOfWork;
    }

    // Implements Figure 21: hold selected slots before booking confirmation.
    public async Task<HoldSlotResponseDto> CreateAsync(Guid userId, HoldSlotRequestDto request)
    {
        var ids = request.TimeSlotIds?.Distinct().ToList() ?? new List<Guid>();
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            // The serializable transaction makes the availability read and hold insert one atomic SQL Server operation.
            await _availability.ValidateAvailabilityForBookingAsync(request.FieldId, request.BookingDate, ids);
            var now = _clock.UtcNow;
            var expires = now.AddMinutes(HoldDurationMinutes);
            var hold = new HoldSlot { UserId = userId, FieldId = request.FieldId, BookingDate = request.BookingDate.Date, ExpiresAt = expires, Status = HoldSlotStatus.Active };
            hold.TimeSlots = ids.Select(id => new HoldSlotDetail { HoldSlotId = hold.Id, TimeSlotId = id }).ToList();
            await _holds.AddAsync(hold);
            await _unitOfWork.CommitAsync();
            return new HoldSlotResponseDto { HoldSlotId = hold.Id, IsSuccess = true, TimeSlotIds = ids, ExpiresAt = expires, Message = "Slots held successfully." };
        }
        catch
        {
            await _unitOfWork.RollbackAsync();
            throw;
        }
    }

    // Implements Figure 21: retrieve a hold.
    public async Task<HoldSlotResponseDto?> GetByIdAsync(Guid holdSlotId)
    {
        var hold = await _holds.GetByIdAsync(holdSlotId);
        return hold is null ? null : ToDto(hold);
    }

    // Implements Figure 21: show only active, non-expired holds for a player.
    public async Task<IEnumerable<HoldSlotResponseDto>> GetActiveByUserAsync(Guid userId)
    {
        var holds = await _holds.GetActiveByUserIdAsync(userId, _clock.UtcNow);
        return holds.Select(ToDto);
    }

    // Implements Figure 21: determine whether a slot is held by another active hold.
    public Task<bool> IsSlotHeldAsync(Guid fieldId, Guid slotId, DateTime bookingDate) =>
        _holds.HasActiveHoldAsync(fieldId, slotId, bookingDate.Date, _clock.UtcNow);

    // Implements Figure 21: release an owned hold; repeated release is safe.
    public async Task ReleaseAsync(Guid holdSlotId, Guid userId)
    {
        await ValidateOwnershipAsync(holdSlotId, userId);
        var hold = await _holds.GetByIdAsync(holdSlotId)!;
        if (hold!.Status is HoldSlotStatus.Released or HoldSlotStatus.Expired) return;
        hold.Status = HoldSlotStatus.Released;
        await _holds.UpdateAsync(hold);
    }

    // Implements Figure 21 scheduled cleanup: expire all due active holds.
    public async Task ReleaseExpiredAsync(DateTime currentTime)
    {
        foreach (var hold in await _holds.GetExpiredAsync(currentTime))
        {
            hold.Status = HoldSlotStatus.Expired;
            await _holds.UpdateAsync(hold);
        }
    }

    // Implements Figure 21: ownership validation.
    public async Task ValidateOwnershipAsync(Guid holdSlotId, Guid userId)
    {
        var hold = await _holds.GetByIdAsync(holdSlotId) ?? throw new ServiceNotFoundException("Hold was not found.");
        if (hold.UserId != userId) throw new ServiceForbiddenException("You do not own this hold.");
    }

    private HoldSlotResponseDto ToDto(HoldSlot hold) => new()
    {
        HoldSlotId = hold.Id,
        IsSuccess = hold.Status == HoldSlotStatus.Active && hold.ExpiresAt > _clock.UtcNow,
        TimeSlotIds = hold.TimeSlots.Select(x => x.TimeSlotId).ToList(),
        ExpiresAt = hold.ExpiresAt,
        Message = hold.Status.ToString()
    };
}
