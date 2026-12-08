using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportManagement.Data;
using SportManagement.DTOs.BookingServices.Responses;
using SportManagement.DTOs.BookingSlots.Responses;
using SportManagement.DTOs.Bookings.Requests;
using SportManagement.DTOs.Bookings.Responses;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Payments.Responses;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Exceptions;
using SportManagement.Services.Interfaces;
using SportManagement.Extensions;
namespace SportManagement.Services.Implements
{
    public class BookingService : IBookingService
    {
        private readonly IBookingRepository _bookingRepo;
        private readonly IBookingSlotService _bookingSlotService;
        private readonly IAvailabilityService _availabilityService;
        private readonly IPricingService _pricingService;
        private readonly IHoldSlotService _holdSlotService;
        private readonly IServiceCatalogService _serviceCatalogService;
        private readonly IBookingExtraService _bookingExtraService;
        private readonly INotificationService _notificationService;
        private readonly IRefundService _refundService;
        private readonly AppDbContext _context;
        private readonly ILogger<BookingService> _logger;
        private readonly PaymentOptions _paymentOptions;
        private const int UnpaidPendingGraceMinutes = 5;
        private const string SystemCancellationPrefix = "[System] ";
        private const int MaxCancellationReasonLength = 500;
        public BookingService(IBookingRepository bookingRepo, IBookingSlotService bookingSlotService, IAvailabilityService availabilityService, IPricingService pricingService, IHoldSlotService holdSlotService, IServiceCatalogService serviceCatalogService, IBookingExtraService bookingExtraService, INotificationService notificationService, IRefundService refundService, AppDbContext context, ILogger<BookingService> logger, IOptions<PaymentOptions> paymentOptions)
        {
            _bookingRepo = bookingRepo;
            _bookingSlotService = bookingSlotService;
            _availabilityService = availabilityService;
            _pricingService = pricingService;
            _holdSlotService = holdSlotService;
            _serviceCatalogService = serviceCatalogService;
            _bookingExtraService = bookingExtraService;
            _notificationService = notificationService;
            _refundService = refundService;
            _context = context;
            _logger = logger;
            _paymentOptions = paymentOptions.Value;
        }

        public async Task<BookingDetailDto> CreateAsync(Guid userId, CreateBookingDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request.TimeSlotIds);
            ArgumentNullException.ThrowIfNull(request.ServiceIds);
            if (!request.BookingDate.HasValue)
                throw new ArgumentException("Booking date is required", nameof(request));
            var slotIds = NormalizeSlotIds(request.TimeSlotIds);
            var serviceQuantities = NormalizeServiceQuantities(request.ServiceIds, request.Services);
            var bookingDate = request.BookingDate.Value;
            var bookingDateTime = bookingDate.ToDateTime(TimeOnly.MinValue);
            var bookingId = await ExecuteSerializableTransactionAsync(async () =>
            {
                var matchingHolds = (await _holdSlotService.GetActiveByUserAsync(userId))
                    .Where(hold => hold.FieldId == request.FieldId
                        && hold.BookingDate == bookingDate
                        && hold.TimeSlotIds.Any(slotIds.Contains))
                    .ToList();
                foreach (var hold in matchingHolds) await _holdSlotService.ValidateOwnershipAsync(hold.HoldSlotId, userId);
                await _availabilityService.ValidateAvailabilityForBookingAsync(request.FieldId, bookingDateTime, slotIds, excludeHoldUserId: userId);
                await _availabilityService.EnsureConsecutiveSlotsAsync(slotIds);
                await _serviceCatalogService.EnsureOfferedOnFieldAsync(request.FieldId, serviceQuantities.Select(s => s.ServiceId));
                var fieldPrice = await _pricingService.CalculateFieldPriceAsync(request.FieldId, slotIds);
                var booking = new Bookings
                {
                    UserId = userId,
                    FieldId = request.FieldId,
                    BookingDate = bookingDate,
                    Status = BookingStatus.Pending,
                    CheckInCode = GenerateCheckInCode()
                };
                await _bookingRepo.AddAsync(booking);
                await _bookingSlotService.AddSlotsAsync(booking.Id, slotIds);
                foreach (var service in serviceQuantities) await _bookingExtraService.AddServiceAsync(booking.Id, service.ServiceId, service.Quantity);
                booking.TotalPrice = fieldPrice + await _bookingExtraService.CalculateTotalAsync(booking.Id);
                await _bookingRepo.UpdateAsync(booking);
                foreach (var hold in matchingHolds) await _holdSlotService.ConfirmAsync(hold.HoldSlotId, userId);
                return booking.Id;
            });

            await NotifySafelyAsync(() => _notificationService.NotifyBookingCreatedAsync(bookingId), "created", bookingId);
            return await GetBookingDetailAsync(bookingId, userId);
        }
        public async Task<BookingDetailDto> GetByIdAsync(Guid bookingId, Guid requesterId)
        {
            ValidateId(bookingId, nameof(bookingId));
            ValidateId(requesterId, nameof(requesterId));
            var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
            if (booking.UserId != requesterId && booking.Field?.SportCenter?.OwnerId != requesterId)
                throw new InvalidOperationException("Requester is not allowed to view this booking");
            return HideCheckInCodeFromOthers(MapToDetailDto(booking), booking, requesterId);
        }

        public async Task<PagedResultDto<BookingResponseDto>> GetByUserAsync(Guid userId, PaginationParams pagination)
        {
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(pagination);
            var (items, totalCount) = await _bookingRepo.GetByUserIdAsync(userId, pagination.PageNumber, pagination.PageSize);
            return new PagedResultDto<BookingResponseDto>(items.Select(MapToResponseDto).ToList(), totalCount, pagination.PageNumber, pagination.PageSize);
        }

        public async Task<PagedResultDto<BookingResponseDto>> GetAllAsync(PaginationParams pagination)
        {
            ArgumentNullException.ThrowIfNull(pagination);
            var (items, totalCount) = await _bookingRepo.GetAllAsync(pagination.PageNumber, pagination.PageSize);
            return new PagedResultDto<BookingResponseDto>(items.Select(item => HideCheckInCodeFromOthers(MapToResponseDto(item), item, null)).ToList(), totalCount, pagination.PageNumber, pagination.PageSize);
        }
        public async Task<BookingDetailDto> UpdateAsync(Guid bookingId, Guid userId, UpdateBookingDto request)
        {
            ValidateId(bookingId, nameof(bookingId));
            ValidateId(userId, nameof(userId));
            ArgumentNullException.ThrowIfNull(request);
            await ExecuteSerializableTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
                EnsurePlayerOwnsBooking(booking, userId);
                EnsurePending(booking);
                var utcNow = DateTime.UtcNow;
                var hasOpenPayment = await _context.Payments.AnyAsync(payment => payment.BookingId == booking.Id && (payment.Status == PaymentStatus.Succeeded || (payment.Status == PaymentStatus.Pending && (payment.ExpiresAt == null || payment.ExpiresAt > utcNow))));
                if (hasOpenPayment)
                    throw new InvalidOperationException("Booking cannot be changed while a payment is in progress. Wait until the payment finishes or expires, then try again");
                var newFieldId = request.FieldId ?? booking.FieldId;
                var newDate = request.BookingDate ?? booking.BookingDate ?? throw new InvalidOperationException("Booking must have date before it can be updated");
                var existingSlotIds = booking.BookingSlots.Select(slot => slot.SlotId).ToHashSet();
                var newSlotIds = request.TimeSlotIds == null ? existingSlotIds.ToList() : NormalizeSlotIds(request.TimeSlotIds);
                var newSlotSet = newSlotIds.ToHashSet();
                var slotsToAdd = newSlotIds.Where(slotId => !existingSlotIds.Contains(slotId)).ToList();
                var slotsToRemove = existingSlotIds.Where(slotId => !newSlotSet.Contains(slotId)).ToList();
                var fieldOrDateChanged = newFieldId != booking.FieldId || newDate != booking.BookingDate;
                var hasBookingChanges = fieldOrDateChanged || slotsToAdd.Count > 0 || slotsToRemove.Count > 0;
                if (!hasBookingChanges) return;
                await _availabilityService.EnsureConsecutiveSlotsAsync(newSlotIds);
                var slotsToCheck = fieldOrDateChanged ? newSlotIds : slotsToAdd;
                if (slotsToCheck.Count > 0)
                {
                    await _availabilityService.ValidateAvailabilityForBookingAsync(newFieldId, newDate.ToDateTime(TimeOnly.MinValue), slotsToCheck, excludeHoldUserId: userId);
                }
                if (newFieldId != booking.FieldId) await _serviceCatalogService.EnsureOfferedOnFieldAsync(newFieldId, booking.BookingServices.Select(extra => extra.ServiceId));
                booking.FieldId = newFieldId;
                booking.BookingDate = newDate;
                await _bookingRepo.UpdateAsync(booking);
                if (slotsToAdd.Count > 0) await _bookingSlotService.AddSlotsAsync(booking.Id, slotsToAdd);
                foreach (var slotId in slotsToRemove)
                {
                    await _bookingSlotService.RemoveSlotAsync(booking.Id, slotId);
                }
                var fieldPrice = await _pricingService.CalculateFieldPriceAsync(newFieldId, newSlotIds);
                booking.TotalPrice = fieldPrice + await _bookingExtraService.CalculateTotalAsync(booking.Id);
                await _bookingRepo.UpdateAsync(booking);
            });
            return await GetBookingDetailAsync(bookingId, userId);
        }
        public async Task<BookingDetailDto> ConfirmAsync(Guid bookingId, Guid ownerId)
        {
            ValidateId(bookingId, nameof(bookingId));
            await ExecuteSerializableTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
                EnsureOwnerAuthorization(booking, ownerId);
                if (booking.Status != BookingStatus.Pending)
                    throw new InvalidOperationException("Only pending bookings can be confirmed");
                var utcNow = DateTime.UtcNow;
                if (await _context.Payments.AnyAsync(p => p.BookingId == booking.Id && p.Status == PaymentStatus.Pending && (p.ExpiresAt == null || p.ExpiresAt > utcNow)))
                    throw new InvalidOperationException("Booking has VNPay payment in progress and cannot be confirmed for payment at the venue");
                var place = await _context.Fields.AsNoTracking()
                    .Where(f => f.Id == booking.FieldId)
                    .Select(f => new { f.Status, CenterStatus = f.SportCenter!.Status })
                    .FirstOrDefaultAsync();
                if (place is null || place.Status != FieldStatus.Active || place.CenterStatus != SportCenterStatus.Active)
                    throw new InvalidOperationException("Field or sport center is not active, booking cannot be confirmed");
                EnsureBookingHasNotEnded(booking);
                booking.Status = BookingStatus.Confirmed;
                booking.PaidAtVenue = true;
                await _bookingRepo.UpdateAsync(booking);
            });
            await NotifySafelyAsync(() => _notificationService.NotifyBookingConfirmedAsync(bookingId), "confirmed", bookingId);
            return await GetBookingDetailAsync(bookingId, ownerId);
        }

        public async Task ConfirmAfterPaymentAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId));
            var outcome = await ExecuteSerializableTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
                if (booking.Status == BookingStatus.Confirmed) return PaymentConfirmationOutcome.AlreadyConfirmed;
                if (booking.Status != BookingStatus.Pending) throw new InvalidOperationException("Only pending bookings can be confirmed after payment");
                var place = await _context.Fields
                    .AsNoTracking()
                    .Where(field => field.Id == booking.FieldId)
                    .Select(field => new { field.Status, CenterStatus = field.SportCenter!.Status })
                    .FirstOrDefaultAsync();
                if (place is null || place.Status != FieldStatus.Active || place.CenterStatus != SportCenterStatus.Active)
                {
                    booking.Status = BookingStatus.Cancelled;
                    booking.CancelledAt = DateTime.UtcNow;
                    booking.CancellationReason = SystemCancellationPrefix + "The field became unavailable before the payment was completed. The payment is refunded in full";
                    await _bookingRepo.UpdateAsync(booking);
                    return PaymentConfirmationOutcome.CancelledBecauseUnavailable;
                }
                booking.Status = BookingStatus.Confirmed;
                await _bookingRepo.UpdateAsync(booking);
                return PaymentConfirmationOutcome.Confirmed;
            });
            if (outcome == PaymentConfirmationOutcome.Confirmed)
            {
                await NotifySafelyAsync(() => _notificationService.NotifyBookingConfirmedAsync(bookingId), "confirmed after payment", bookingId);
            }
            else if (outcome == PaymentConfirmationOutcome.CancelledBecauseUnavailable)
            {
                decimal? refundAmount = null;
                try { refundAmount = Math.Max(await _refundService.GetNetPaidAsync(bookingId), 0m); }
                catch (Exception exception) { _logger.LogWarning(exception, "Could not read the refund amount of booking {BookingId}", bookingId); }
                await NotifySafelyAsync(() => _notificationService.NotifyBookingCancelledAsync(bookingId, refundAmount), "cancelled because the field became unavailable", bookingId);
                throw new InvalidOperationException("The booking was cancelled because its field or sport center became unavailable during payment");
            }
        }

        private enum PaymentConfirmationOutcome
        {
            Confirmed,
            AlreadyConfirmed,
            CancelledBecauseUnavailable
        }

        // Quy ước check-in khi hoàn thành booking:
        // - Không bắt buộc check-in mới được hoàn thành, vì mã check-in chỉ có trên máy khách;
        //   nhân viên quên quét mã thì sau trận không lấy được mã nữa.
        // - Completed + CheckedInAt có giá trị: khách đã đến, xác minh bằng mã.
        // - Completed + CheckedInAt = null: chủ sân tự xác nhận khách đã chơi (không quét mã).
        // - Không tự điền CheckedInAt ở đây, để giữ đúng ý nghĩa "đã quét mã".
        public async Task<BookingDetailDto> CompleteAsync(Guid bookingId, Guid ownerId)
        {
            ValidateId(bookingId, nameof(bookingId));
            await ExecuteSerializableTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
                EnsureOwnerAuthorization(booking, ownerId);
                if (booking.Status != BookingStatus.Confirmed) throw new InvalidOperationException("Only confirmed bookings can be completed");
                EnsureBookingHasEnded(booking);
                booking.Status = BookingStatus.Completed;
                await _bookingRepo.UpdateAsync(booking);
            });
            await NotifySafelyAsync(() => _notificationService.NotifyBookingCompletedAsync(bookingId), "completed", bookingId);
            return await GetBookingDetailAsync(bookingId, ownerId);
        }

        public async Task<BookingResponseDto> CheckInAsync(Guid bookingId, Guid ownerId, string checkInCode)
        {
            ValidateId(bookingId, nameof(bookingId));
            ValidateId(ownerId, nameof(ownerId));
            ArgumentException.ThrowIfNullOrWhiteSpace(checkInCode);
            var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
            EnsureOwnerAuthorization(booking, ownerId);
            if (booking.Status != BookingStatus.Confirmed) throw new InvalidOperationException("Only confirmed bookings can be checked in");
            if (!string.Equals(booking.CheckInCode, checkInCode, StringComparison.Ordinal)) throw new InvalidOperationException("Check-in code is invalid");
            EnsureBookingHasNotEnded(booking);
            if (booking.CheckedInAt == null)
            {
                booking.CheckedInAt = DateTime.UtcNow;
                await _bookingRepo.UpdateAsync(booking);
            }
            return HideCheckInCodeFromOthers(MapToResponseDto(booking), booking, ownerId);
        }

        public async Task<BookingDetailDto> MarkNoShowAsync(Guid bookingId, Guid ownerId)
        {
            ValidateId(bookingId, nameof(bookingId));
            ValidateId(ownerId, nameof(ownerId));
            var wasMarkedNoShow = await ExecuteSerializableTransactionAsync(async () =>
            {
                var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
                await _context.Entry(booking).ReloadAsync();
                EnsureOwnerAuthorization(booking, ownerId);
                if (booking.Status == BookingStatus.NoShow) return false;
                if (booking.Status != BookingStatus.Confirmed) throw new InvalidOperationException("Only confirmed bookings can be marked as noshow");
                if (!HasFirstSlotStarted(booking)) throw new InvalidOperationException("Booking can only be marked as noshow after its first slot has started");
                if (booking.CheckedInAt != null) throw new InvalidOperationException("Checked-in booking cannot be marked as noshow");
                booking.Status = BookingStatus.NoShow;
                await _bookingRepo.UpdateAsync(booking);
                return true;
            });
            if (wasMarkedNoShow)
            {
                await NotifySafelyAsync(() => _notificationService.NotifyBookingNoShowAsync(bookingId), "no-show", bookingId);
            }
            return await GetBookingDetailAsync(bookingId, ownerId);
        }
        public async Task<int> ExpireUnpaidPendingAsync()
        {
            const int batchSize = 100;
            const int maximumBatches = 50;
            var lastProcessedId = Guid.Empty;
            var expiredCount = 0;
            var batchCount = 0;
            while (batchCount < maximumBatches)
            {
                var now = AppTime.Now;
                var utcNow = DateTime.UtcNow;
                var abandonedBefore = GetUnpaidPendingCutoff(utcNow);
                var candidateIds = await _context.Bookings
                    .AsNoTracking()
                    .Where(booking => booking.Status == BookingStatus.Pending
                        && booking.Id.CompareTo(lastProcessedId) > 0
                        && ((booking.CreatedAt < abandonedBefore
                                && !_context.Payments.Any(payment => payment.BookingId == booking.Id
                                    && (payment.Status == PaymentStatus.Succeeded
                                        || (payment.Status == PaymentStatus.Pending
                                            && (payment.ExpiresAt == null || payment.ExpiresAt > utcNow)))))
                            || !booking.BookingDate.HasValue
                            || !booking.BookingSlots.Any(bookingSlot => bookingSlot.Slot != null
                                && bookingSlot.Slot.StartTime.HasValue)
                            || booking.BookingDate.Value < DateOnly.FromDateTime(now)
                            || (booking.BookingDate.Value == DateOnly.FromDateTime(now)
                                && booking.BookingSlots.Any(bookingSlot => bookingSlot.Slot != null
                                    && bookingSlot.Slot.StartTime.HasValue
                                    && bookingSlot.Slot.StartTime.Value < TimeOnly.FromDateTime(now)))))
                    .OrderBy(booking => booking.Id)
                    .Select(booking => booking.Id)
                    .Take(batchSize)
                    .ToListAsync();
                if (candidateIds.Count == 0) break;
                batchCount++;
                foreach (var bookingId in candidateIds)
                {
                    lastProcessedId = bookingId;
                    try
                    {
                        var expired = await ExecuteSerializableTransactionAsync(async () =>
                        {
                            var booking = await _bookingRepo.GetByIdAsync(bookingId);
                            if (booking is null) return false;
                            await _context.Entry(booking).ReloadAsync();
                            if (booking.Status != BookingStatus.Pending) return false;
                            if (!booking.BookingDate.HasValue)
                            {
                                _logger.LogDebug("Pending booking {BookingId} has no date and was skipped during expiry", bookingId);
                                return false;
                            }
                            if (booking.BookingSlots.Count == 0)
                            {
                                _logger.LogDebug("Pending booking {BookingId} has no slots and was skipped during expiry", bookingId);
                                return false;
                            }
                            DateTime firstSlotStart;
                            try
                            {
                                firstSlotStart = GetBookingStartTime(booking);
                            }
                            catch (InvalidOperationException)
                            {
                                _logger.LogDebug("Pending booking {BookingId} has no slot start time and was skipped during expiry", bookingId);
                                return false;
                            }
                            var hasStarted = firstSlotStart < AppTime.Now;
                            var cutoffUtc = GetUnpaidPendingCutoff(DateTime.UtcNow);
                            var checkUtc = DateTime.UtcNow;
                            var isAbandoned = booking.CreatedAt < cutoffUtc
                                && !await _context.Payments.AnyAsync(payment => payment.BookingId == bookingId
                                    && (payment.Status == PaymentStatus.Succeeded
                                        || (payment.Status == PaymentStatus.Pending
                                            && (payment.ExpiresAt == null || payment.ExpiresAt > checkUtc))));
                            if (!hasStarted && !isAbandoned)
                                return false;
                            var successfulPayments = await _context.Payments
                                .Where(payment => payment.BookingId == bookingId && payment.Status == PaymentStatus.Succeeded)
                                .Select(payment => payment.Amount)
                                .ToListAsync();
                            if (successfulPayments.Count > 1) throw new InvalidOperationException($"Booking {bookingId} has more than one succeeded payment; this is data inconsistency");
                            var paid = successfulPayments.Sum();
                            var refunded = await _context.Refunds
                                .Where(refund => refund.Payment != null
                                    && refund.Payment.BookingId == bookingId
                                    && refund.Status != RefundStatus.Rejected)
                                .SumAsync(refund => (decimal?)refund.Amount) ?? 0m;
                            if (paid - refunded > 0m)
                            {
                                _logger.LogCritical("Pending booking {BookingId} has positive NetPaid and was not expired", bookingId);
                                return false;
                            }
                            booking.Status = BookingStatus.Expired;
                            if (!hasStarted)
                                booking.CancellationReason = SystemCancellationPrefix + "Booking was not paid in time";
                            await _bookingRepo.UpdateAsync(booking);
                            return true;
                        });

                        if (expired) expiredCount++;
                    }
                    catch (ConcurrencyConflictException exception)
                    {
                        _logger.LogWarning(exception, "Concurrency conflict while expiring pending booking {BookingId}; it will be retried on the next run", bookingId);
                    }
                    catch (Exception exception)
                    {
                        _logger.LogError(exception, "Failed to expire pending booking {BookingId}; other bookings will continue.", bookingId);
                    }
                }
                if (candidateIds.Count < batchSize) break;
            }
            if (batchCount == maximumBatches) _logger.LogWarning("Pending booking expiry reached its per-run limit of {MaximumBatches} batches.", maximumBatches);
            return expiredCount;
        }

        private DateTime GetUnpaidPendingCutoff(DateTime utcNow)
        {
            return utcNow.AddMinutes(-(_paymentOptions.PaymentExpiryMinutes + UnpaidPendingGraceMinutes));
        }

        public Task<BookingDetailDto> CancelAsync(Guid bookingId, Guid userId, string reason)
        {
            return CancelBookingAsync(bookingId, userId, reason, CancellationKind.Player);
        }

        public async Task<BookingCancellationEligibilityDto> CanCancelAsync(Guid bookingId, Guid userId)
        {
            ValidateId(bookingId, nameof(bookingId));
            ValidateId(userId, nameof(userId));
            var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
            EnsurePlayerOwnsBooking(booking, userId);
            var quote = await _refundService.GetCancellationRefundQuoteAsync(bookingId);
            string? reason = null;
            if (booking.Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
                reason = "Only pending or confirmed bookings can be cancelled";
            else if (HasFirstSlotStarted(booking))
                reason = "Booking cannot be cancelled after its first slot has started";
            else if (quote.NetPaid > 0m && !quote.IsSupported)
                reason = quote.Message ?? "Payment is not supported for refunds";
            return new BookingCancellationEligibilityDto
            {
                IsAllowed = reason is null,
                Reason = reason,
                RefundPercentage = quote.RefundPercentage,
                RefundAmount = quote.RefundAmount,
                IsRefundSupported = quote.IsSupported
            };
        }

        public Task<BookingDetailDto> RejectAsync(Guid bookingId, Guid ownerId, string reason)
        {
            return CancelBookingAsync(bookingId, ownerId, reason, CancellationKind.Rejection);
        }

        public Task<BookingDetailDto> CancelByOwnerAsync(Guid bookingId, Guid ownerId, string reason)
        {
            return CancelBookingAsync(bookingId, ownerId, reason, CancellationKind.Owner);
        }

        private async Task<BookingDetailDto> CancelBookingAsync(Guid bookingId, Guid requesterId, string reason, CancellationKind cancellationKind)
        {
            ValidateId(bookingId, nameof(bookingId));
            ValidateId(requesterId, nameof(requesterId));
            ArgumentNullException.ThrowIfNull(reason);
            var prefix = GetCancellationPrefix(cancellationKind);
            var storedReason = BuildCancellationReason(prefix, reason);
            var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
            EnsureCancellationAuthorization(booking, requesterId, cancellationKind);
            if (booking.Status == BookingStatus.Cancelled)
            {
                EnsureMatchingCancellationPrefix(booking, prefix);
                await RetryRefundIfNeededAsync(booking, requesterId, cancellationKind);
                return await GetBookingDetailAsync(bookingId, requesterId);
            }
            EnsureCancellationStatus(booking, cancellationKind);
            if (cancellationKind == CancellationKind.Player)
                EnsureFirstSlotHasNotStarted(booking);
            if (cancellationKind == CancellationKind.Owner)
                EnsureBookingHasNotEnded(booking);
            var quote = await _refundService.GetCancellationRefundQuoteAsync(bookingId);
            EnsureRefundSupportedBeforeCancellation(quote);
            var transitioned = await ExecuteSerializableTransactionAsync(async () =>
            {
                var currentBooking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
                await _context.Entry(currentBooking).ReloadAsync();
                EnsureCancellationAuthorization(currentBooking, requesterId, cancellationKind);
                if (currentBooking.Status == BookingStatus.Cancelled)
                {
                    EnsureMatchingCancellationPrefix(currentBooking, prefix);
                    return false;
                }
                EnsureCancellationStatus(currentBooking, cancellationKind);
                if (cancellationKind == CancellationKind.Player) EnsureFirstSlotHasNotStarted(currentBooking);
                if (cancellationKind == CancellationKind.Owner) EnsureBookingHasNotEnded(currentBooking);
                currentBooking.Status = BookingStatus.Cancelled;
                currentBooking.CancelledAt = DateTime.UtcNow;
                currentBooking.CancellationReason = storedReason;
                await _bookingRepo.UpdateAsync(currentBooking);
                await CloseOpenRecoveriesAsync(bookingId);
                return true;
            });

            if (transitioned)
            {
                var freshQuote = await _refundService.GetCancellationRefundQuoteAsync(bookingId);
                var refundAmount = !freshQuote.IsSupported ? (decimal?)null
                    : cancellationKind == CancellationKind.Player ? Math.Max(freshQuote.RefundAmount, 0m) : Math.Max(freshQuote.NetPaid, 0m);
                Func<Task> notification = cancellationKind == CancellationKind.Player ? () => _notificationService.NotifyOwnerBookingCancelledAsync(bookingId, refundAmount) : () => _notificationService.NotifyBookingCancelledAsync(bookingId, refundAmount); await NotifySafelyAsync(notification, "cancelled", bookingId);
                if (freshQuote.NetPaid > 0m && !freshQuote.IsSupported)
                {
                    _logger.LogCritical("Booking {BookingId} is cancelled with money paid, but its refund is unsupported and requires manual handling", bookingId);
                    throw new InvalidOperationException("Booking is cancelled, but its refund is unsupported and manual handling is required");
                }
                await CreateCancellationRefundIfNeededAsync(bookingId, requesterId, cancellationKind, storedReason, freshQuote, retry: false);
            }
            else
            {
                var cancelledBooking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
                EnsureMatchingCancellationPrefix(cancelledBooking, prefix);
                await RetryRefundIfNeededAsync(cancelledBooking, requesterId, cancellationKind);
            }
            return await GetBookingDetailAsync(bookingId, requesterId);
        }

        private async Task CloseOpenRecoveriesAsync(Guid bookingId)
        {
            var openStatuses = new[] { BookingRecoveryStatus.Pending, BookingRecoveryStatus.OptionsAvailable, BookingRecoveryStatus.AwaitingUserConfirmation };
            var recoveryIds = await _context.BookingRecoveries
                .Where(recovery => recovery.BookingId == bookingId && openStatuses.Contains(recovery.Status))
                .Select(recovery => recovery.Id)
                .ToListAsync();
            if (recoveryIds.Count == 0)
                return;
            var now = DateTime.UtcNow;
            await _context.RecoveryOptions
                .Where(option => recoveryIds.Contains(option.RecoveryId) && option.Status == RecoveryOptionStatus.Available)
                .ExecuteUpdateAsync(setters => setters.SetProperty(option => option.Status, RecoveryOptionStatus.Expired));
            await _context.BookingRecoveries
                .Where(recovery => recoveryIds.Contains(recovery.Id))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(recovery => recovery.Status, BookingRecoveryStatus.Cancelled)
                    .SetProperty(recovery => recovery.ResolvedAt, now));
        }

        private async Task RetryRefundIfNeededAsync(Bookings booking, Guid requesterId, CancellationKind cancellationKind)
        {
            var existingRefunds = await _refundService.GetByBookingIdAsync(booking.Id, requesterId);
            if (existingRefunds.Count > 0) return;
            var quote = await _refundService.GetCancellationRefundQuoteAsync(booking.Id);
            EnsureRefundSupportedBeforeCancellation(quote);
            if (quote.NetPaid <= 0m) return;
            if (cancellationKind == CancellationKind.Player && HasFirstSlotStarted(booking))
            {
                var exception = new InvalidOperationException("Booking is cancelled, but the refund must be handled manually with the owner");
                _logger.LogCritical(exception, "Refund for cancelled booking {BookingId} requires manual handling", booking.Id);
                throw exception;
            }
            if (cancellationKind == CancellationKind.Player && quote.RefundAmount <= 0m) return;
            await CreateCancellationRefundIfNeededAsync(booking.Id, requesterId, cancellationKind, booking.CancellationReason!, quote, retry: true);
        }

        private async Task CreateCancellationRefundIfNeededAsync(Guid bookingId, Guid requesterId, CancellationKind cancellationKind, string storedReason, SportManagement.DTOs.Refunds.Responses.CancellationRefundQuoteDto quote, bool retry)
        {
            if (quote.NetPaid <= 0m || (cancellationKind == CancellationKind.Player && quote.RefundAmount <= 0m)) return;
            try
            {
                await _refundService.CreateAsync(cancellationKind == CancellationKind.Player ? requesterId : null,
                    new CreateRefundRequestDto
                    {
                        BookingId = bookingId,
                        InitiatorType = cancellationKind switch
                        {
                            CancellationKind.Player => RefundInitiatorType.PlayerCancellation,
                            CancellationKind.Rejection => RefundInitiatorType.OwnerRejection,
                            _ => RefundInitiatorType.OwnerCancellation
                        },
                        Reason = TruncateRefundReason(GetDisplayCancellationReason(storedReason))
                    });
            }
            catch (Exception exception)
            {
                _logger.LogCritical(exception, "Booking {BookingId} is cancelled, but its refund request failed; retry={Retry}", bookingId, retry);
                throw new InvalidOperationException("Booking is cancelled, but the refund request must be retried", exception);
            }
        }

        private static void EnsureRefundSupportedBeforeCancellation(SportManagement.DTOs.Refunds.Responses.CancellationRefundQuoteDto quote)
        {
            if (quote.NetPaid > 0m && !quote.IsSupported)
                throw new InvalidOperationException(quote.Message ?? "Payment is not supported for refunds; the booking was not cancelled");
        }

        private static void EnsureCancellationAuthorization(Bookings booking, Guid requesterId, CancellationKind cancellationKind)
        {
            if (cancellationKind == CancellationKind.Player)
                EnsurePlayerOwnsBooking(booking, requesterId);
            else
                EnsureOwnerAuthorization(booking, requesterId);
        }

        private static void EnsureCancellationStatus(Bookings booking, CancellationKind cancellationKind)
        {
            if (cancellationKind == CancellationKind.Rejection)
            {
                if (booking.Status != BookingStatus.Pending)
                    throw new InvalidOperationException("Only Pending bookings can be rejected");
                return;
            }
            if (cancellationKind == CancellationKind.Owner && booking.Status != BookingStatus.Confirmed)
                throw new InvalidOperationException("Only Confirmed bookings can be cancelled by the owner. Reject a Pending booking instead");
            if (booking.Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
                throw new InvalidOperationException("Only pending or confirmed bookings can be cancelled");
        }

        private static void EnsureFirstSlotHasNotStarted(Bookings booking)
        {
            if (HasFirstSlotStarted(booking))
                throw new InvalidOperationException("Booking cannot be cancelled after its first slot has started");
        }

        private static bool HasFirstSlotStarted(Bookings booking)
        {
            return AppTime.Now >= GetBookingStartTime(booking);
        }

        private static DateTime GetBookingStartTime(Bookings booking)
        {
            if (!booking.BookingDate.HasValue)
                throw new InvalidOperationException("Booking must have date");
            var startTimes = booking.BookingSlots
                .Where(slot => slot.Slot?.StartTime.HasValue == true)
                .Select(slot => slot.Slot!.StartTime!.Value)
                .ToList();
            if (startTimes.Count == 0)
                throw new InvalidOperationException("Booking has no slot with start time");
            return booking.BookingDate.Value.ToDateTime(startTimes.Min());
        }

        private static string GetCancellationPrefix(CancellationKind cancellationKind)
        {
            return cancellationKind switch
            {
                CancellationKind.Player => "[Player] ",
                CancellationKind.Owner => "[Owner] ",
                _ => "[Reject] "
            };
        }

        private static string BuildCancellationReason(string prefix, string reason)
        {
            var normalizedReason = reason.Trim();
            if (normalizedReason.Length == 0 || normalizedReason.Length > MaxCancellationReasonLength)
                throw new ArgumentException($"Cancellation reason must contain between 1 and {MaxCancellationReasonLength} characters", nameof(reason));
            return prefix + normalizedReason;
        }

        private static void EnsureMatchingCancellationPrefix(Bookings booking, string expectedPrefix)
        {
            var knownPrefixes = new[] { "[Player] ", "[Owner] ", "[Reject] " };
            if (booking.CancellationReason is null || !knownPrefixes.Any(prefix => booking.CancellationReason.StartsWith(prefix, StringComparison.Ordinal)))
                throw new InvalidOperationException("Booking is already cancelled and has no recognized cancellation prefix; refund retry is not allowed");
            if (!booking.CancellationReason.StartsWith(expectedPrefix, StringComparison.Ordinal))
                throw new InvalidOperationException("Booking is already cancelled by someone else or for another reason");
        }

        private static string? GetDisplayCancellationReason(string? reason)
        {
            if (reason is null) return null;
            foreach (var prefix in new[] { "[Player] ", "[Owner] ", "[Reject] ", SystemCancellationPrefix })
            {
                if (reason.StartsWith(prefix, StringComparison.Ordinal))
                    return reason[prefix.Length..];
            }
            return reason;
        }

        private static string? TruncateRefundReason(string? reason)
        {
            const int maximumRefundReasonLength = 450;
            return reason is { Length: > maximumRefundReasonLength } ? reason[..maximumRefundReasonLength] : reason;
        }

        private enum CancellationKind
        {
            Player,
            Owner,
            Rejection
        }

        private async Task<T> ExecuteSerializableTransactionAsync<T>(Func<Task<T>> operation)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var result = await operation();
                await transaction.CommitAsync();
                return result;
            }
            catch (Exception exception)
            {
                try
                {
                    await transaction.RollbackAsync();
                }
                catch (Exception rollbackException)
                {
                    _logger.LogError(rollbackException, "Rollback failed while handling a booking operation failure");
                }
                if (ContainsSqlServerDeadlock(exception))
                    throw new ConcurrencyConflictException("The booking operation conflicted with another database transaction. Please retry the request", exception);
                throw;
            }
        }

        private async Task ExecuteSerializableTransactionAsync(Func<Task> operation)
        {
            await ExecuteSerializableTransactionAsync(async () => { await operation(); return true; });
        }

        private async Task NotifySafelyAsync(Func<Task> notification, string eventName, Guid bookingId)
        {
            try
            {
                await notification();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to send the {EventName} notification for booking {BookingId}", eventName, bookingId);
            }
        }

        private async Task<BookingDetailDto> GetBookingDetailAsync(Guid bookingId, Guid viewerId)
        {
            var booking = await _bookingRepo.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException("Booking not found");
            return HideCheckInCodeFromOthers(MapToDetailDto(booking), booking, viewerId);
        }

        private static T HideCheckInCodeFromOthers<T>(T response, Bookings booking, Guid? viewerId) where T : BookingResponseDto
        {
            if (viewerId is null || booking.UserId != viewerId.Value) response.CheckInCode = null;
            return response;
        }

        private static void EnsurePlayerOwnsBooking(Bookings booking, Guid userId)
        {
            if (booking.UserId != userId)
                throw new UnauthorizedAccessException("Only booking's player can perform this operation");
        }

        private static void EnsureOwnerAuthorization(Bookings booking, Guid ownerId)
        {
            ValidateId(ownerId, nameof(ownerId));
            if (booking.Field?.SportCenter?.OwnerId != ownerId)
                throw new UnauthorizedAccessException("Only sportcenter owner can perform this operation");
        }

        private static void EnsurePending(Bookings booking)
        {
            if (booking.Status != BookingStatus.Pending)
                throw new InvalidOperationException("Only pending bookings can be updated");
        }

        private static void EnsureBookingHasEnded(Bookings booking)
        {
            if (AppTime.Now <= GetBookingEndTime(booking))
                throw new InvalidOperationException("Booking cannot be completed until its last slot has ended");
        }

        private static void EnsureBookingHasNotEnded(Bookings booking)
        {
            if (AppTime.Now > GetBookingEndTime(booking))
                throw new InvalidOperationException("Booking's last slot has already ended");
        }

        private static DateTime GetBookingEndTime(Bookings booking)
        {
            if (!booking.BookingDate.HasValue)
                throw new InvalidOperationException("Booking must have date");
            var endTimes = booking.BookingSlots
                .Where(slot => slot.Slot?.EndTime.HasValue == true)
                .Select(slot => slot.Slot!.EndTime!.Value)
                .ToList();
            if (endTimes.Count == 0)
                throw new InvalidOperationException("Booking has no slot with end time");
            return booking.BookingDate.Value.ToDateTime(endTimes.Max());
        }

        public async Task<PagedResultDto<OwnerBookingRowDto>> GetByOwnerAsync(Guid ownerId, OwnerBookingQueryDto query)
        {
            ValidateId(ownerId, nameof(ownerId));
            ArgumentNullException.ThrowIfNull(query);
            return await PageBookingRowsAsync(OwnerBookingsQuery(ownerId), query);
        }

        public async Task<PagedResultDto<OwnerBookingRowDto>> GetForAdminAsync(OwnerBookingQueryDto query)
        {
            ArgumentNullException.ThrowIfNull(query);
            return await PageBookingRowsAsync(BookingRowsQuery(), query);
        }

        private static async Task<PagedResultDto<OwnerBookingRowDto>> PageBookingRowsAsync(IQueryable<Bookings> bookings, OwnerBookingQueryDto query)
        {
            if (query.SportCenterId.HasValue)
                bookings = bookings.Where(b => b.Field!.SportCenterId == query.SportCenterId.Value);
            if (query.FieldId.HasValue)
                bookings = bookings.Where(b => b.FieldId == query.FieldId.Value);
            if (query.Date.HasValue)
                bookings = bookings.Where(b => b.BookingDate == query.Date.Value);
            if (query.Status.HasValue)
                bookings = bookings.Where(b => b.Status == query.Status.Value);
            var totalCount = await bookings.CountAsync();
            var items = await bookings
                .OrderByDescending(b => b.BookingDate)
                .ThenBy(b => b.BookingSlots.Min(bs => bs.Slot!.StartTime))
                .ThenBy(b => b.Id)
                .Skip((query.PageNumber - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToListAsync();
            return new PagedResultDto<OwnerBookingRowDto>(items.Select(MapToOwnerRowDto).ToList(), totalCount, query.PageNumber, query.PageSize);
        }

        public async Task<OwnerBookingRowDto> GetByCheckInCodeAsync(Guid ownerId, string checkInCode)
        {
            ValidateId(ownerId, nameof(ownerId));
            ArgumentException.ThrowIfNullOrWhiteSpace(checkInCode);
            var code = checkInCode.Trim().Replace(" ", string.Empty).ToUpperInvariant();
            var booking = await OwnerBookingsQuery(ownerId)
                .Where(b => b.CheckInCode == code)
                .OrderByDescending(b => b.CreatedAt)
                .FirstOrDefaultAsync()
                ?? throw new KeyNotFoundException("No booking of your sport centers has this check-in code");
            return MapToOwnerRowDto(booking);
        }

        private IQueryable<Bookings> OwnerBookingsQuery(Guid ownerId)
        {
            return BookingRowsQuery().Where(b => b.Field!.SportCenter!.OwnerId == ownerId);
        }
        private IQueryable<Bookings> BookingRowsQuery()
        {
            return _context.Bookings
                .AsNoTracking()
                .Include(b => b.Field).ThenInclude(f => f!.SportCenter)
                .Include(b => b.User)
                .Include(b => b.BookingSlots).ThenInclude(bs => bs.Slot)
                .Where(b => b.Field != null && b.Field.SportCenter != null);
        }

        private static OwnerBookingRowDto MapToOwnerRowDto(Bookings booking)
        {
            return new OwnerBookingRowDto
            {
                Id = booking.Id,
                BookingDate = booking.BookingDate,
                Status = booking.Status,
                TotalPrice = booking.TotalPrice,
                CreatedAt = booking.CreatedAt,
                PaidAtVenue = booking.PaidAtVenue,
                CheckedInAt = booking.CheckedInAt,
                FieldId = booking.FieldId,
                FieldName = booking.Field?.FieldName ?? string.Empty,
                FieldType = booking.Field?.FieldType ?? string.Empty,
                SportCenterId = booking.Field?.SportCenterId ?? Guid.Empty,
                SportCenterName = booking.Field?.SportCenter?.CenterName ?? string.Empty,
                PlayerId = booking.UserId,
                PlayerName = booking.User?.Name,
                PlayerPhone = booking.User?.PhoneNumber,
                BookingSlots = booking.BookingSlots
                    .OrderBy(bs => bs.Slot?.StartTime)
                    .Select(bs => new BookingSlotDto
                    {
                        Id = bs.Id,
                        BookingId = bs.BookingId,
                        SlotId = bs.SlotId,
                        StartTime = bs.Slot?.StartTime,
                        EndTime = bs.Slot?.EndTime
                    })
                    .ToList()
            };
        }

        private static string GenerateCheckInCode()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var code = new char[8];
            for (var index = 0; index < code.Length; index++) code[index] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
            return new string(code);
        }

        private static List<Guid> NormalizeSlotIds(IEnumerable<Guid> slotIds)
        {
            var normalized = slotIds.ToList();
            if (normalized.Count == 0)
                throw new ArgumentException("At least one time slot must be provided.", nameof(slotIds));
            if (normalized.Any(id => id == Guid.Empty))
                throw new ArgumentException("Time slot IDs must not contain empty GUIDs.", nameof(slotIds));
            if (normalized.Distinct().Count() != normalized.Count)
                throw new ArgumentException("Time slot IDs must not contain duplicates.", nameof(slotIds));
            return normalized;
        }

        private static List<(Guid ServiceId, int Quantity)> NormalizeServiceQuantities(IEnumerable<Guid> serviceIds, IEnumerable<BookingServiceItemDto>? services)
        {
            var hasLegacyIds = serviceIds.Any();
            var hasServices = services != null && services.Any();
            if (hasLegacyIds && hasServices)
                throw new ArgumentException("Send either Services or ServiceIds, not both.", nameof(services));
            var lines = hasServices ? services!.Select(item => (ServiceId: item.ServiceId, Quantity: item.Quantity)).ToList() : serviceIds.Select(id => (ServiceId: id, Quantity: 1)).ToList(); if (lines.Any(line => line.ServiceId == Guid.Empty))
                throw new ArgumentException("Service IDs must not contain empty GUIDs.", nameof(serviceIds));
            if (lines.Any(line => line.Quantity <= 0))
                throw new ArgumentException("Service quantities must be greater than zero.", nameof(services));
            return lines
                .GroupBy(line => line.ServiceId)
                .Select(group => (ServiceId: group.Key, Quantity: group.Sum(line => line.Quantity)))
                .OrderBy(item => item.ServiceId)
                .ToList();
        }

        private static bool ContainsSqlServerDeadlock(Exception exception)
        {
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (current is SqlException sqlException && sqlException.Number == 1205)
                    return true;
            }
            return false;
        }

        private static void ValidateId(Guid id, string parameterName)
        {
            if (id == Guid.Empty) throw new ArgumentException("ID must not be empty.", parameterName);
        }

        private static BookingResponseDto MapToResponseDto(Bookings booking)
        {
            return new BookingResponseDto
            {
                Id = booking.Id,
                UserId = booking.UserId,
                FieldId = booking.FieldId,
                BookingDate = booking.BookingDate,
                TotalPrice = booking.TotalPrice,
                Status = booking.Status,
                CheckInCode = booking.CheckInCode,
                CreatedAt = booking.CreatedAt,
                CancelledAt = booking.CancelledAt,
                CancellationReason = GetDisplayCancellationReason(booking.CancellationReason),
                PaidAtVenue = booking.PaidAtVenue,
                CheckedInAt = booking.CheckedInAt,
                FieldName = booking.Field?.FieldName,
                FieldType = booking.Field?.FieldType,
                SportCenterId = booking.Field?.SportCenterId,
                SportCenterName = booking.Field?.SportCenter?.CenterName,
                SportCenterAddress = booking.Field?.SportCenter?.Address,
                StartTime = booking.BookingSlots.Select(slot => slot.Slot?.StartTime).Where(time => time.HasValue).Min(),
                EndTime = booking.BookingSlots.Select(slot => slot.Slot?.EndTime).Where(time => time.HasValue).Max(),
                ActiveRecoveryId = GetActiveRecovery(booking)?.Id,
                RecoveryExpiresAt = GetActiveRecovery(booking)?.ExpiresAt
            };
        }

        private static BookingRecoveries? GetActiveRecovery(Bookings booking)
        {
            return booking.BookingRecoveries
                .Where(r => r.Status is BookingRecoveryStatus.Pending or BookingRecoveryStatus.OptionsAvailable or BookingRecoveryStatus.AwaitingUserConfirmation or BookingRecoveryStatus.Failed)
                .OrderByDescending(r => r.CreatedAt)
                .FirstOrDefault();
        }

        private static BookingDetailDto MapToDetailDto(Bookings booking)
        {
            var response = new BookingDetailDto();
            var baseResponse = MapToResponseDto(booking);
            response.Id = baseResponse.Id;
            response.UserId = baseResponse.UserId;
            response.FieldId = baseResponse.FieldId;
            response.BookingDate = baseResponse.BookingDate;
            response.TotalPrice = baseResponse.TotalPrice;
            response.Status = baseResponse.Status;
            response.CheckInCode = baseResponse.CheckInCode;
            response.CreatedAt = baseResponse.CreatedAt;
            response.CancelledAt = baseResponse.CancelledAt;
            response.CancellationReason = baseResponse.CancellationReason;
            response.PaidAtVenue = baseResponse.PaidAtVenue;
            response.CheckedInAt = baseResponse.CheckedInAt;
            response.FieldName = baseResponse.FieldName;
            response.FieldType = baseResponse.FieldType;
            response.SportCenterId = baseResponse.SportCenterId;
            response.SportCenterName = baseResponse.SportCenterName;
            response.SportCenterAddress = baseResponse.SportCenterAddress;
            response.StartTime = baseResponse.StartTime;
            response.EndTime = baseResponse.EndTime;
            response.ActiveRecoveryId = baseResponse.ActiveRecoveryId;
            response.RecoveryExpiresAt = baseResponse.RecoveryExpiresAt;
            response.BookingSlots = booking.BookingSlots
                .OrderBy(slot => slot.Slot?.StartTime)
                .ThenBy(slot => slot.SlotId)
                .Select(slot => new BookingSlotDto
                {
                    Id = slot.Id,
                    BookingId = slot.BookingId,
                    SlotId = slot.SlotId,
                    StartTime = slot.Slot?.StartTime,
                    EndTime = slot.Slot?.EndTime
                })
                .ToList();
            response.BookingServices = booking.BookingServices
                .OrderBy(service => service.Service?.ServiceName, StringComparer.Ordinal)
                .ThenBy(service => service.ServiceId)
                .Select(service => new BookingServiceDto
                {
                    Id = service.Id,
                    BookingId = service.BookingId,
                    ServiceId = service.ServiceId,
                    ServiceName = service.Service?.ServiceName ?? string.Empty,
                    Quantity = service.Quantity,
                    Price = service.Price
                })
                .ToList();
            response.Payments = booking.Payments
                .OrderByDescending(payment => payment.CreatedAt)
                .Select(payment => new PaymentResponseDto
                {
                    Id = payment.Id,
                    BookingId = payment.BookingId,
                    Amount = payment.Amount,
                    PaymentMethod = payment.PaymentMethod,
                    Status = payment.Status,
                    PaidAt = payment.PaidAt,
                    CreatedAt = payment.CreatedAt ?? DateTime.MinValue,
                    ExpiresAt = payment.ExpiresAt,
                    GatewayTransactionNo = payment.GatewayTransactionNo,
                    GatewayResponseCode = payment.GatewayResponseCode
                })
                .ToList();
            return response;
        }
    }
}