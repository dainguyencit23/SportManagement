using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using SportManagement.Data;
using SportManagement.DTOs.HoldSlots.Requests;
using SportManagement.DTOs.HoldSlots.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class HoldSlotService : IHoldSlotService
    {
        private const string SavepointName = "HoldSlotService";
        private readonly IAvailabilityService _availabilityService;
        private readonly IHoldSlotRepository _holdSlotRepo;
        private readonly AppDbContext _context;
        private readonly ILogger<HoldSlotService> _logger;
        private readonly int _durationMinutes;

        public HoldSlotService(IAvailabilityService availabilityService, IHoldSlotRepository holdSlotRepo, AppDbContext context, ILogger<HoldSlotService> logger, IOptions<HoldSlotOptions> options)
        {
            _availabilityService = availabilityService;
            _holdSlotRepo = holdSlotRepo;
            _context = context;
            _logger = logger;
            _durationMinutes = options.Value.DurationMinutes;
        }

        public async Task<HoldSlotResponseDto> CreateAsync(Guid userId, HoldSlotRequestDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (userId == Guid.Empty)
                throw new ArgumentException("User id must not be empty", nameof(userId));
            if (request.FieldId == Guid.Empty)
                throw new ArgumentException("Field id must not be empty", nameof(request));
            ArgumentNullException.ThrowIfNull(request.TimeSlotIds);
            var requestedSlotIds = request.TimeSlotIds.ToList();
            if (requestedSlotIds.Count == 0)
                throw new ArgumentException("At least one slot must be provided", nameof(request));
            if (requestedSlotIds.Any(slotId => slotId == Guid.Empty))
                throw new ArgumentException("Slot ids must not contain empty guids", nameof(request));
            if (requestedSlotIds.Distinct().Count() != requestedSlotIds.Count)
                throw new ArgumentException("Slot ids must not contain duplicates", nameof(request));
            if (_durationMinutes <= 0)
                throw new InvalidOperationException("Hold duration must be greater than zero");
            HoldSlotResponseDto? response = null;
            await ExecuteInTransactionAsync(async () =>
            {
                await _availabilityService.ValidateAvailabilityForBookingAsync(request.FieldId, request.BookingDate.ToDateTime(TimeOnly.MinValue), requestedSlotIds, excludeHoldUserId: null);
                var now = UtcNow;
                var hold = new HoldSlot
                {
                    UserId = userId,
                    FieldId = request.FieldId,
                    BookingDate = request.BookingDate,
                    ExpiresAt = now.AddMinutes(_durationMinutes),
                    CreatedAt = now,
                    Status = HoldSlotStatus.Active,
                    TimeSlots = requestedSlotIds.Select(slotId => new HoldSlotDetail
                    {
                        TimeSlotId = slotId
                    }).ToList()
                };
                try
                {
                    await _holdSlotRepo.AddAsync(hold);
                }
                catch
                {
                    foreach (var detail in hold.TimeSlots)
                        _context.Entry(detail).State = EntityState.Detached;
                    _context.Entry(hold).State = EntityState.Detached;
                    throw;
                }
                response = MapResponse(hold, "Slots held successfully.");
            });
            return response!;
        }

        public async Task<HoldSlotResponseDto?> GetByIdAsync(Guid holdSlotId)
        {
            if (holdSlotId == Guid.Empty)
                throw new ArgumentException("Hold slot id must not be empty", nameof(holdSlotId));
            var hold = await _holdSlotRepo.GetByIdNoTrackingAsync(holdSlotId);
            return hold == null ? null : MapResponse(hold, "Hold slot retrieved successfully");
        }

        public async Task<IEnumerable<HoldSlotResponseDto>> GetActiveByUserAsync(Guid userId)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("User id must not be empty", nameof(userId));
            var holds = await _holdSlotRepo.GetActiveByUserIdAsync(userId, UtcNow);
            return holds
                .OrderBy(hold => hold.ExpiresAt)
                .ThenBy(hold => hold.Id)
                .Select(hold => MapResponse(hold, "Active hold retrieved successfully"))
                .ToList();
        }

        public async Task<bool> IsSlotHeldAsync(Guid fieldId, Guid slotId, DateTime bookingDate)
        {
            if (fieldId == Guid.Empty)
                throw new ArgumentException("Field id must not be empty", nameof(fieldId));
            if (slotId == Guid.Empty)
                throw new ArgumentException("Slot id must not be empty.", nameof(slotId));
            return await _holdSlotRepo.HasActiveHoldAsync(fieldId, slotId, DateOnly.FromDateTime(bookingDate), UtcNow);
        }

        public async Task ReleaseAsync(Guid holdSlotId, Guid userId)
        {
            if (holdSlotId == Guid.Empty)
                throw new ArgumentException("Hold slot id must not be empty", nameof(holdSlotId));
            if (userId == Guid.Empty)
                throw new ArgumentException("User id must not be empty", nameof(userId));
            var hold = await _holdSlotRepo.GetByIdNoTrackingAsync(holdSlotId) ?? throw new KeyNotFoundException("Hold slot not found");
            if (hold.UserId != userId)
                throw new InvalidOperationException("Hold slot does not belong to this user");
            if (hold.Status is HoldSlotStatus.Released or HoldSlotStatus.Expired)
                return;
            if (hold.Status == HoldSlotStatus.Confirmed)
                throw new InvalidOperationException("Hold slot has already been converted");
            if (hold.Status != HoldSlotStatus.Active)
                throw new InvalidOperationException("Hold slot cannot be released in its current state");
            var updatedRows = await _context.HoldSlots
                .Where(currentHold => currentHold.Id == holdSlotId && currentHold.UserId == userId && currentHold.Status == HoldSlotStatus.Active)
                .ExecuteUpdateAsync(setters => setters.SetProperty(currentHold => currentHold.Status, HoldSlotStatus.Released));
            if (updatedRows > 0) return;
            var latestHold = await _holdSlotRepo.GetByIdNoTrackingAsync(holdSlotId) ?? throw new KeyNotFoundException("Hold slot not found");
            if (latestHold.UserId != userId)
                throw new InvalidOperationException("Hold slot does not belong to this user");
            if (latestHold.Status is HoldSlotStatus.Released or HoldSlotStatus.Expired)
                return;
            if (latestHold.Status == HoldSlotStatus.Confirmed)
                throw new InvalidOperationException("Hold slot has already been converted");
            throw new InvalidOperationException("Hold slot could not be released because its state changed");
        }

        public async Task ConfirmAsync(Guid holdSlotId, Guid userId)
        {
            if (holdSlotId == Guid.Empty)
                throw new ArgumentException("Hold slot id must not be empty", nameof(holdSlotId));
            if (userId == Guid.Empty)
                throw new ArgumentException("User id must not be empty", nameof(userId));
            var updatedRows = await _context.HoldSlots
                .Where(currentHold => currentHold.Id == holdSlotId && currentHold.UserId == userId && currentHold.Status == HoldSlotStatus.Active)
                .ExecuteUpdateAsync(setters => setters.SetProperty(currentHold => currentHold.Status, HoldSlotStatus.Confirmed));
            if (updatedRows == 0)
                throw new InvalidOperationException("Hold slot is no longer active");
        }

        public async Task ReleaseExpiredAsync(DateTime currentTime)
        {
            await _context.HoldSlots
                .Where(hold => hold.Status == HoldSlotStatus.Active && hold.ExpiresAt <= currentTime)
                .ExecuteUpdateAsync(setters => setters.SetProperty(hold => hold.Status, HoldSlotStatus.Expired));
        }

        public async Task ValidateOwnershipAsync(Guid holdSlotId, Guid userId)
        {
            if (holdSlotId == Guid.Empty)
                throw new ArgumentException("Hold slot id must not be empty", nameof(holdSlotId));
            if (userId == Guid.Empty)
                throw new ArgumentException("User id must not be empty", nameof(userId));
            var hold = await _holdSlotRepo.GetByIdNoTrackingAsync(holdSlotId) ?? throw new KeyNotFoundException("Hold slot not found");
            if (hold.UserId != userId)
                throw new InvalidOperationException("Hold slot does not belong to this user");
            if (hold.Status != HoldSlotStatus.Active || hold.ExpiresAt <= UtcNow)
                throw new InvalidOperationException("Hold slot is no longer active");
        }

        private async Task ExecuteInTransactionAsync(Func<Task> operation)
        {
            var currentTransaction = _context.Database.CurrentTransaction;
            if (currentTransaction != null)
            {
                if (currentTransaction.GetDbTransaction().IsolationLevel != System.Data.IsolationLevel.Serializable)
                    throw new InvalidOperationException("CreateAsync requires serializable transaction");
                var supportsSavepoints = currentTransaction.SupportsSavepoints;
                if (supportsSavepoints)
                    await currentTransaction.CreateSavepointAsync(SavepointName);
                try
                {
                    await operation();
                    if (supportsSavepoints)
                        await currentTransaction.ReleaseSavepointAsync(SavepointName);
                }
                catch
                {
                    try
                    {
                        if (supportsSavepoints)
                            await currentTransaction.RollbackToSavepointAsync(SavepointName);
                        else
                            await currentTransaction.RollbackAsync();
                    }
                    catch (Exception rollbackException)
                    {
                        _logger.LogError(rollbackException, "Rollback failed while handling a hold-slot creation failure");
                    }
                    throw;
                }
                return;
            }
            var executionStrategy = _context.Database.CreateExecutionStrategy();
            await executionStrategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                try
                {
                    await operation();
                    await transaction.CommitAsync();
                }
                catch
                {
                    try
                    {
                        await transaction.RollbackAsync();
                    }
                    catch (Exception rollbackException)
                    {
                        _logger.LogError(rollbackException, "Rollback failed while handling a hold-slot creation failure");
                    }
                    throw;
                }
            });
        }

        private static HoldSlotResponseDto MapResponse(HoldSlot hold, string message)
        {
            return new HoldSlotResponseDto
            {
                IsSuccess = true,
                HoldSlotId = hold.Id,
                FieldId = hold.FieldId,
                BookingDate = hold.BookingDate,
                TimeSlotIds = hold.TimeSlots
                    .Select(detail => detail.TimeSlotId)
                    .OrderBy(slotId => slotId)
                    .ToList(),
                ExpiresAt = hold.ExpiresAt,
                Message = message
            };
        }

        private static DateTime UtcNow => DateTime.UtcNow;
    }
}