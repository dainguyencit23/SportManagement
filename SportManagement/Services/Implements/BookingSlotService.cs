using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SportManagement.Data;
using SportManagement.DTOs.BookingSlots.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class BookingSlotService : IBookingSlotService
    {
        private static readonly BookingStatus[] OccupyingStatuses =
        {
            BookingStatus.Pending,
            BookingStatus.Confirmed,
            BookingStatus.RecoveryRequired
        };

        private const string SavepointName = "BookingSlotService";

        private readonly IBookingSlotRepository _bookingSlotRepo;
        private readonly IBookingRepository _bookingRepo;
        private readonly ITimeSlotRepository _timeSlotRepo;
        private readonly AppDbContext _context;
        private readonly ILogger<BookingSlotService> _logger;

        public BookingSlotService(
            IBookingSlotRepository bookingSlotRepo,
            IBookingRepository bookingRepo,
            ITimeSlotRepository timeSlotRepo,
            AppDbContext context,
            ILogger<BookingSlotService> logger)
        {
            _bookingSlotRepo = bookingSlotRepo;
            _bookingRepo = bookingRepo;
            _timeSlotRepo = timeSlotRepo;
            _context = context;
            _logger = logger;
        }

        public async Task<IEnumerable<BookingSlotDto>> GetByBookingIdAsync(Guid bookingId)
        {
            var bookingSlots = await _bookingSlotRepo.GetByBookingIdAsync(bookingId);
            return bookingSlots.Select(bookingSlot => new BookingSlotDto
            {
                Id = bookingSlot.Id,
                BookingId = bookingSlot.BookingId,
                SlotId = bookingSlot.SlotId,
                StartTime = bookingSlot.Slot?.StartTime,
                EndTime = bookingSlot.Slot?.EndTime
            }).ToList();
        }

        public Task<IEnumerable<Guid>> GetBookedSlotIdsAsync(Guid fieldId, DateTime bookingDate)
        {
            return _bookingSlotRepo.GetBookedSlotIdsAsync(
                fieldId,
                DateOnly.FromDateTime(bookingDate),
                OccupyingStatuses);
        }

        public async Task AddSlotsAsync(Guid bookingId, IEnumerable<Guid> slotIds)
        {
            ArgumentNullException.ThrowIfNull(slotIds);

            if (bookingId == Guid.Empty)
                throw new KeyNotFoundException("Booking not found.");

            var requestedSlotIds = slotIds.ToList();
            if (requestedSlotIds.Count == 0)
                throw new ArgumentException("At least one slot must be provided.", nameof(slotIds));

            if (requestedSlotIds.Distinct().Count() != requestedSlotIds.Count)
                throw new ArgumentException("Slot IDs must not contain duplicates.", nameof(slotIds));

            if (requestedSlotIds.Any(slotId => slotId == Guid.Empty))
                throw new KeyNotFoundException($"Time slots not found: {FormatSlotIds(requestedSlotIds.Where(slotId => slotId == Guid.Empty))}.");

            await ExecuteInTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdWithBookingSlotsNoTrackingAsync(bookingId)
                    ?? throw new KeyNotFoundException("Booking not found.");

                EnsurePendingBooking(booking);

                if (!booking.BookingDate.HasValue)
                    throw new InvalidOperationException("The booking must have a booking date before slots can be added.");

                var existingSlotIds = booking.BookingSlots
                    .Select(bookingSlot => bookingSlot.SlotId)
                    .ToHashSet();
                var alreadyInBooking = requestedSlotIds
                    .Where(existingSlotIds.Contains)
                    .ToList();
                if (alreadyInBooking.Count > 0)
                    throw new InvalidOperationException(
                        $"These slots already belong to the booking: {FormatSlotIds(alreadyInBooking)}.");

                var existingTimeSlots = await _timeSlotRepo.GetByIdsAsync(requestedSlotIds);
                var foundSlotIds = existingTimeSlots.Select(slot => slot.Id).ToHashSet();
                var missingSlotIds = requestedSlotIds
                    .Where(slotId => !foundSlotIds.Contains(slotId))
                    .ToList();
                if (missingSlotIds.Count > 0)
                    throw new KeyNotFoundException($"Time slots not found: {FormatSlotIds(missingSlotIds)}.");

                var occupiedSlotIds = await _bookingSlotRepo.GetBookedSlotIdsAsync(
                    booking.FieldId,
                    booking.BookingDate.Value,
                    OccupyingStatuses,
                    booking.Id);
                var occupiedSlotIdSet = occupiedSlotIds.ToHashSet();
                var conflicts = requestedSlotIds
                    .Where(occupiedSlotIdSet.Contains)
                    .ToList();
                if (conflicts.Count > 0)
                    throw new InvalidOperationException(
                        $"These slots are already occupied for the booking's field and date: {FormatSlotIds(conflicts)}.");

                var bookingSlotsToAdd = requestedSlotIds.Select(slotId => new BookingSlots
                {
                    BookingId = booking.Id,
                    SlotId = slotId
                }).ToList();

                try
                {
                    await _bookingSlotRepo.AddRangeAsync(bookingSlotsToAdd);
                }
                catch
                {
                    foreach (var bookingSlot in bookingSlotsToAdd)
                    {
                        booking.BookingSlots.Remove(bookingSlot);
                        _context.Entry(bookingSlot).State = EntityState.Detached;
                    }

                    throw;
                }
            });
        }

        public async Task RemoveSlotAsync(Guid bookingId, Guid slotId)
        {
            if (bookingId == Guid.Empty)
                throw new KeyNotFoundException("Booking not found.");

            if (slotId == Guid.Empty)
                throw new KeyNotFoundException("The slot is not part of this booking.");

            await ExecuteInTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdWithBookingSlotsNoTrackingAsync(bookingId)
                    ?? throw new KeyNotFoundException("Booking not found.");

                EnsurePendingBooking(booking);

                var bookingSlot = booking.BookingSlots
                    .FirstOrDefault(existingSlot => existingSlot.SlotId == slotId)
                    ?? throw new KeyNotFoundException("The slot is not part of this booking.");

                if (booking.BookingSlots.Count <= 1)
                    throw new InvalidOperationException("A booking must retain at least one slot.");

                await _bookingSlotRepo.DeleteAsync(bookingSlot.Id);
            });
        }

        private async Task ExecuteInTransactionAsync(Func<Task> operation)
        {
            var currentTransaction = _context.Database.CurrentTransaction;
            if (currentTransaction != null)
            {
                // ADDED: Require Serializable isolation before savepoints or booking-slot queries.
                if (currentTransaction.GetDbTransaction().IsolationLevel != System.Data.IsolationLevel.Serializable)
                    throw new InvalidOperationException("AddSlotsAsync and RemoveSlotAsync require a Serializable transaction.");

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
                        _logger.LogError(rollbackException, "Rollback failed while handling a booking-slot operation failure.");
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
                        _logger.LogError(rollbackException, "Rollback failed while handling a booking-slot operation failure.");
                    }

                    throw;
                }
            });
        }

        private static void EnsurePendingBooking(Bookings booking)
        {
            if (booking.Status != BookingStatus.Pending)
                throw new InvalidOperationException("Slots can only be added to or removed from Pending bookings.");
        }

        private static string FormatSlotIds(IEnumerable<Guid> slotIds)
        {
            return string.Join(", ", slotIds);
        }
    }
}