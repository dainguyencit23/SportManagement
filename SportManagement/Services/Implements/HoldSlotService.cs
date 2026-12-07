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
    /// <summary>Creates and manages time-limited holds for field time slots.</summary>
    public class HoldSlotService : IHoldSlotService
    {
        private const string SavepointName = "HoldSlotService";

        private readonly IAvailabilityService _availabilityService;
        private readonly IHoldSlotRepository _holdSlotRepo;
        private readonly AppDbContext _context;
        private readonly ILogger<HoldSlotService> _logger;
        private readonly int _durationMinutes;

        /// <summary>Initializes the service with availability, persistence, transaction, and duration dependencies.</summary>
        public HoldSlotService(
            IAvailabilityService availabilityService,
            IHoldSlotRepository holdSlotRepo,
            AppDbContext context,
            ILogger<HoldSlotService> logger,
            IOptions<HoldSlotOptions> options)
        {
            _availabilityService = availabilityService;
            _holdSlotRepo = holdSlotRepo;
            _context = context;
            _logger = logger;
            _durationMinutes = options.Value.DurationMinutes;
        }

        /// <summary>Creates a time-limited hold with UTC expiry derived from HoldSlot:DurationMinutes (Figure 21).</summary>
        /// <remarks>Requires Serializable isolation; an active repeat hold is rejected.</remarks>
        public async Task<HoldSlotResponseDto> CreateAsync(Guid userId, HoldSlotRequestDto request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (userId == Guid.Empty)
                throw new ArgumentException("User ID must not be empty.", nameof(userId));

            if (request.FieldId == Guid.Empty)
                throw new ArgumentException("Field ID must not be empty.", nameof(request));

            ArgumentNullException.ThrowIfNull(request.TimeSlotIds);
            var requestedSlotIds = request.TimeSlotIds.ToList();
            if (requestedSlotIds.Count == 0)
                throw new ArgumentException("At least one slot must be provided.", nameof(request));

            if (requestedSlotIds.Any(slotId => slotId == Guid.Empty))
                throw new ArgumentException("Slot IDs must not contain empty GUIDs.", nameof(request));

            if (requestedSlotIds.Distinct().Count() != requestedSlotIds.Count)
                throw new ArgumentException("Slot IDs must not contain duplicates.", nameof(request));

            if (_durationMinutes <= 0)
                throw new InvalidOperationException("Hold duration must be greater than zero.");

            HoldSlotResponseDto? response = null;
            await ExecuteInTransactionAsync(async () =>
            {
                // TEAM-DECISION: Reject a repeated active hold; the alternative is to extend or replace the user's existing hold.
                // RULE: Figure 21 — Recheck availability inside the Serializable transaction before inserting the hold.
                await _availabilityService.ValidateAvailabilityForBookingAsync(
                    request.FieldId,
                    request.BookingDate.ToDateTime(TimeOnly.MinValue),
                    requestedSlotIds,
                    excludeHoldUserId: null);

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

        /// <summary>Gets a hold by ID without checking whether the caller may access it.</summary>
        /// <remarks>This method does not check access; callers must enforce authorization.</remarks>
        public async Task<HoldSlotResponseDto?> GetByIdAsync(Guid holdSlotId)
        {
            if (holdSlotId == Guid.Empty)
                throw new ArgumentException("Hold slot ID must not be empty.", nameof(holdSlotId));

            var hold = await _holdSlotRepo.GetByIdNoTrackingAsync(holdSlotId);
            return hold == null ? null : MapResponse(hold, "Hold slot retrieved successfully.");
        }

        /// <summary>Gets the user's active, unexpired holds in deterministic order.</summary>
        public async Task<IEnumerable<HoldSlotResponseDto>> GetActiveByUserAsync(Guid userId)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("User ID must not be empty.", nameof(userId));

            var holds = await _holdSlotRepo.GetActiveByUserIdAsync(userId, UtcNow);
            return holds
                .OrderBy(hold => hold.ExpiresAt)
                .ThenBy(hold => hold.Id)
                .Select(hold => MapResponse(hold, "Active hold retrieved successfully."))
                .ToList();
        }

        /// <summary>Checks whether any user has an active, unexpired hold on the slot for the calendar date (Figure 20).</summary>
        public async Task<bool> IsSlotHeldAsync(Guid fieldId, Guid slotId, DateTime bookingDate)
        {
            if (fieldId == Guid.Empty)
                throw new ArgumentException("Field ID must not be empty.", nameof(fieldId));

            if (slotId == Guid.Empty)
                throw new ArgumentException("Slot ID must not be empty.", nameof(slotId));

            // RULE: Figure 20 — Only an active, unexpired hold for this field, slot, and calendar date blocks availability.
            return await _holdSlotRepo.HasActiveHoldAsync(
                fieldId,
                slotId,
                DateOnly.FromDateTime(bookingDate),
                UtcNow);
        }

        /// <summary>Releases an Active hold owned by the user.</summary>
        /// <remarks>Released and Expired holds are idempotent no-ops; Confirmed holds throw. Does not open a transaction.</remarks>
        public async Task ReleaseAsync(Guid holdSlotId, Guid userId)
        {
            if (holdSlotId == Guid.Empty)
                throw new ArgumentException("Hold slot ID must not be empty.", nameof(holdSlotId));

            if (userId == Guid.Empty)
                throw new ArgumentException("User ID must not be empty.", nameof(userId));

            var hold = await _holdSlotRepo.GetByIdNoTrackingAsync(holdSlotId)
                ?? throw new KeyNotFoundException("Hold slot not found.");

            if (hold.UserId != userId)
                throw new InvalidOperationException("The hold slot does not belong to this user.");

            // ASSUMPTION: Confirmed holds have been converted by the booking flow; Released and Expired releases are idempotent no-ops.
            if (hold.Status is HoldSlotStatus.Released or HoldSlotStatus.Expired)
                return;

            if (hold.Status == HoldSlotStatus.Confirmed)
                throw new InvalidOperationException("The hold slot has already been converted.");

            if (hold.Status != HoldSlotStatus.Active)
                throw new InvalidOperationException("The hold slot cannot be released in its current state.");

            var updatedRows = await _context.HoldSlots
                .Where(currentHold => currentHold.Id == holdSlotId
                    && currentHold.UserId == userId
                    && currentHold.Status == HoldSlotStatus.Active)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    currentHold => currentHold.Status,
                    HoldSlotStatus.Released));

            if (updatedRows > 0)
                return;

            var latestHold = await _holdSlotRepo.GetByIdNoTrackingAsync(holdSlotId)
                ?? throw new KeyNotFoundException("Hold slot not found.");

            if (latestHold.UserId != userId)
                throw new InvalidOperationException("The hold slot does not belong to this user.");

            if (latestHold.Status is HoldSlotStatus.Released or HoldSlotStatus.Expired)
                return;

            if (latestHold.Status == HoldSlotStatus.Confirmed)
                throw new InvalidOperationException("The hold slot has already been converted.");

            throw new InvalidOperationException("The hold slot could not be released because its state changed.");
        }

        /// <summary>Marks an Active hold owned by the user as Confirmed after it has been converted into a booking.</summary>
        /// <remarks>Does not open a transaction; the booking flow calls it inside its own transaction.</remarks>
        public async Task ConfirmAsync(Guid holdSlotId, Guid userId)
        {
            if (holdSlotId == Guid.Empty)
                throw new ArgumentException("Hold slot ID must not be empty.", nameof(holdSlotId));

            if (userId == Guid.Empty)
                throw new ArgumentException("User ID must not be empty.", nameof(userId));

            var updatedRows = await _context.HoldSlots
                .Where(currentHold => currentHold.Id == holdSlotId
                    && currentHold.UserId == userId
                    && currentHold.Status == HoldSlotStatus.Active)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    currentHold => currentHold.Status,
                    HoldSlotStatus.Confirmed));

            if (updatedRows == 0)
                throw new InvalidOperationException("The hold slot is no longer active.");
        }

        /// <summary>Marks overdue active holds as expired (Figure 28).</summary>
        /// <remarks>currentTime must be UTC; this method does not open a transaction.</remarks>
        public async Task ReleaseExpiredAsync(DateTime currentTime)
        {
            // RULE: Figure 28 — The scheduled job expires active holds whose UTC expiry time has passed.
            await _context.HoldSlots
                .Where(hold => hold.Status == HoldSlotStatus.Active && hold.ExpiresAt <= currentTime)
                .ExecuteUpdateAsync(setters => setters.SetProperty(
                    hold => hold.Status,
                    HoldSlotStatus.Expired));
        }

        /// <summary>Validates that the hold exists, belongs to the user, and remains active.</summary>
        /// <remarks>Read-only and does not open a transaction; expiry is checked against UTC now.</remarks>
        public async Task ValidateOwnershipAsync(Guid holdSlotId, Guid userId)
        {
            if (holdSlotId == Guid.Empty)
                throw new ArgumentException("Hold slot ID must not be empty.", nameof(holdSlotId));

            if (userId == Guid.Empty)
                throw new ArgumentException("User ID must not be empty.", nameof(userId));

            var hold = await _holdSlotRepo.GetByIdNoTrackingAsync(holdSlotId)
                ?? throw new KeyNotFoundException("Hold slot not found.");

            if (hold.UserId != userId)
                throw new InvalidOperationException("The hold slot does not belong to this user.");

            if (hold.Status != HoldSlotStatus.Active || hold.ExpiresAt <= UtcNow)
                throw new InvalidOperationException("The hold slot is no longer active.");
        }

        private async Task ExecuteInTransactionAsync(Func<Task> operation)
        {
            var currentTransaction = _context.Database.CurrentTransaction;
            if (currentTransaction != null)
            {
                if (currentTransaction.GetDbTransaction().IsolationLevel != System.Data.IsolationLevel.Serializable)
                    throw new InvalidOperationException("CreateAsync requires a Serializable transaction.");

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
                        _logger.LogError(rollbackException, "Rollback failed while handling a hold-slot creation failure.");
                    }

                    throw;
                }

                return;
            }

            var executionStrategy = _context.Database.CreateExecutionStrategy();
            // TEAM-DECISION: EnableRetryOnFailure is not configured, so the execution strategy never retries. If it is enabled later, hold creation needs a stable operation id or commit verification, because a retry after an ambiguous commit could create a second hold.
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
                        _logger.LogError(rollbackException, "Rollback failed while handling a hold-slot creation failure.");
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
