using SportManagement.DTOs.Notifications.Requests;
using SportManagement.DTOs.Notifications.Responses;
using SportManagement.DTOs.Notifications;
using Microsoft.AspNetCore.SignalR;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
using SportManagement.Hubs;
using System.Globalization;

namespace SportManagement.Services.Implements
{
    public class NotificationService : INotificationService
    {
        private const int MaxTitleLength = 150;
        private const int MaxPageSize = 50;
        private readonly INotificationRepository _notificationRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly IPaymentRepository _paymentRepository;
        private readonly IRefundRepository _refundRepository;
        private readonly IBookingRecoveryRepository _bookingRecoveryRepository;
        private readonly IUserRepository _userRepository;
        private readonly ISportCenterRepository _sportCenterRepository;
        private readonly IHubContext<NotificationHub> _hubContext;
        private readonly ILogger<NotificationService> _logger;
        public NotificationService(INotificationRepository notificationRepository, IBookingRepository bookingRepository, IPaymentRepository paymentRepository, IRefundRepository refundRepository, IBookingRecoveryRepository bookingRecoveryRepository, IUserRepository userRepository, ISportCenterRepository sportCenterRepository, IHubContext<NotificationHub> hubContext, ILogger<NotificationService> logger)
        {
            _notificationRepository = notificationRepository;
            _bookingRepository = bookingRepository;
            _paymentRepository = paymentRepository;
            _refundRepository = refundRepository;
            _bookingRecoveryRepository = bookingRecoveryRepository;
            _userRepository = userRepository;
            _sportCenterRepository = sportCenterRepository;
            _hubContext = hubContext;
            _logger = logger;
        }

        public async Task<NotificationDto> CreateAsync(CreateNotificationDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            ValidateUserId(request.UserId);
            if (string.IsNullOrWhiteSpace(request.Title))
                throw new ArgumentException("Title is required", nameof(request));
            if (request.Title.Trim().Length > MaxTitleLength)
                throw new ArgumentException($"Title cannot exceed {MaxTitleLength} characters", nameof(request));
            if (string.IsNullOrWhiteSpace(request.Message))
                throw new ArgumentException("Message is required", nameof(request));
            if (!Enum.IsDefined(typeof(NotificationTypes), request.Type))
                throw new ArgumentException("Invalid notification type", nameof(request));
            var notification = new Notifications
            {
                UserId = request.UserId,
                Title = request.Title.Trim(),
                Description = request.Message.Trim(),
                Type = (int)request.Type,
                BookingId = request.BookingId,
                RecoveryId = request.RecoveryId,
                Status = NotificationStatus.Pending
            };
            await _notificationRepository.AddAsync(notification);
            var notificationDto = MapToDto(notification);
            try
            {
                await _hubContext.Clients
                    .Group(notification.UserId.ToString())
                    .SendAsync("ReceiveNotification", notificationDto);
                notification.Status = NotificationStatus.Sent;
            }
            catch (Exception ex)
            {
                notification.Status = NotificationStatus.Failed;
                _logger.LogError(ex, "Failed to send notification {NotificationId} to user {UserId}", notification.Id, notification.UserId);
            }
            try
            {
                await _notificationRepository.UpdateAsync(notification);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to store the delivery status of notification {NotificationId}", notification.Id);
            }
            return notificationDto;
        }

        public async Task<NotificationDto?> GetByIdAsync(Guid notificationId, Guid userId)
        {
            ValidateUserId(userId);
            if (notificationId == Guid.Empty)
                throw new ArgumentException("NotificationId is required", nameof(notificationId));
            var notification = await _notificationRepository.GetByIdAsync(notificationId);
            if (notification == null || notification.UserId != userId)
                return null;
            return MapToDto(notification);
        }

        public async Task<NotificationListResponseDto> GetByUserIdAsync(Guid userId, int pageNumber, int pageSize)
        {
            ValidateUserId(userId);
            ValidatePagination(pageNumber, pageSize);
            var (items, totalCount, unreadCount) = await _notificationRepository.GetByUserIdAsync(userId, pageNumber, pageSize);
            return new NotificationListResponseDto
            {
                Notifications = items.Select(MapToDto).ToList(),
                TotalCount = totalCount,
                UnreadCount = unreadCount,
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
            };
        }

        private static void ValidatePagination(int pageNumber, int pageSize)
        {
            if (pageNumber < 1)
                throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number must be at least 1");

            if (pageSize < 1 || pageSize > MaxPageSize)
                throw new ArgumentOutOfRangeException(nameof(pageSize), $"Page size must be between 1 and {MaxPageSize}");
        }

        public async Task<int> GetUnreadCountAsync(Guid userId)
        {
            ValidateUserId(userId);
            return await _notificationRepository.GetUnreadCountAsync(userId);
        }

        public async Task<bool> MarkAsReadAsync(Guid userId, MarkNotificationAsReadDto request)
        {
            ValidateUserId(userId);
            ArgumentNullException.ThrowIfNull(request);
            if (request.NotificationId == Guid.Empty)
                throw new ArgumentException("NotificationId is required", nameof(request));
            return await _notificationRepository.MarkAsReadAsync(request.NotificationId, userId);
        }

        public async Task<int> MarkAllAsReadAsync(Guid userId)
        {
            ValidateUserId(userId);
            return await _notificationRepository.MarkAllAsReadAsync(userId);
        }

        public async Task NotifyRegistrationSucceededAsync(Guid userId)
        {
            ValidateUserId(userId);
            var user = await _userRepository.GetByIdAsync(userId) ?? throw new KeyNotFoundException($"User '{userId}' was not found");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = user.Id,
                Title = "Registration succeeded",
                Message = "You have registered successfully",
                Type = NotificationTypes.RegistrationSucceeded
            });
        }

        public Task NotifyBookingCreatedAsync(Guid bookingId)
        {
            return NotifyBookingAsync(bookingId, NotificationTypes.BookingCreated, "Booking created", "Your booking has been created successfully");
        }

        public async Task NotifyBookingConfirmedAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId), "BookingId");
            var booking = await _bookingRepository.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException($"Booking '{bookingId}' was not found");
            var message = booking.PaidAtVenue ? "Your booking has been confirmed by the sport center. Please pay at the venue" : "Your booking has been confirmed";
            await NotifyBookingAsync(bookingId, NotificationTypes.BookingConfirmed, "Booking confirmed", message);
        }

        public async Task NotifyBookingCompletedAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId), "BookingId");
            var booking = await _bookingRepository.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException($"Booking '{bookingId}' was not found");
            var message = booking.PaidAtVenue
                ? "Your booking has been completed. This booking is paid at the venue; if you have not paid yet, please settle it at the sport center counter"
                : "Your booking has been completed";
            await NotifyBookingAsync(bookingId, NotificationTypes.BookingCompleted, "Booking completed", message);
        }

        public Task NotifyBookingCancelledAsync(Guid bookingId, decimal? refundAmount = null)
        {
            return NotifyBookingAsync(bookingId, NotificationTypes.BookingCancelled, "Booking cancelled", "Your booking has been cancelled", refundAmount, includeRefund: true);
        }

        public async Task NotifyBookingsCancelledBySuspensionAsync(IEnumerable<Guid> bookingIds, IReadOnlyDictionary<Guid, decimal>? refundAmounts = null)
        {
            var ids = bookingIds?.Where(id => id != Guid.Empty).Distinct().ToList();
            if (ids == null || ids.Count == 0)
                return;
            foreach (var bookingId in ids)
            {
                try
                {
                    decimal? refundAmount = refundAmounts != null && refundAmounts.TryGetValue(bookingId, out var amount) ? amount : null;
                    await NotifyBookingAsync(bookingId, NotificationTypes.BookingsCancelledBySuspension, "Booking cancelled due to sport center suspension", "Your booking has been cancelled due to the suspension of the sport center", refundAmount, includeRefund: true);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Suspension notification failed for booking {BookingId}", bookingId);
                }
            }
        }

        public async Task NotifyOwnerBookingCancelledAsync(Guid bookingId, decimal? pendingRefundAmount = null)
        {
            ValidateId(bookingId, nameof(bookingId), "BookingId");
            var booking = await _bookingRepository.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException($"Booking '{bookingId}' was not found");
            var sportCenter = booking.Field?.SportCenter ?? throw new KeyNotFoundException($"The sport center for booking '{bookingId}' was not found");
            var owner = await _userRepository.GetByIdAsync(sportCenter.OwnerId) ?? throw new KeyNotFoundException($"Owner '{sportCenter.OwnerId}' was not found");
            var place = $"{booking.Field?.FieldName} ({sportCenter.CenterName}) on {booking.BookingDate:dd/MM/yyyy}";
            var approvalRequired = pendingRefundAmount > 0m;
            var noRefundMessage = booking.PaidAtVenue ? $"Player cancelled the booking at {place}. This booking was paid at the venue; refund the player in cash according to the cancellation policy" : $"Player cancelled the booking at {place}. No refund is due";
            await CreateAsync(new CreateNotificationDto
            {
                UserId = owner.Id,
                BookingId = booking.Id,
                Title = approvalRequired ? "Refund approval requested" : "Booking cancelled",
                Message = approvalRequired ? $"Player cancelled the booking at {place}. Refund of {FormatMoney(pendingRefundAmount!.Value)} is waiting for your approval" : noRefundMessage,
                Type = approvalRequired ? NotificationTypes.RefundApprovalRequested : NotificationTypes.BookingCancelled
            });
        }

        public async Task NotifyBookingNoShowAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId), "BookingId");
            var booking = await _bookingRepository.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException($"Booking '{bookingId}' was not found");
            var message = booking.PaidAtVenue
                ? "Your booking has been marked as a no-show. This booking was to be paid at the venue, so nothing was charged online. Please contact the sport center if you think this is a mistake"
                : "Your booking has been marked as a no-show";
            await NotifyBookingAsync(bookingId, NotificationTypes.BookingNoShow, "Booking no-show", message);
        }

        private async Task NotifyBookingAsync(Guid bookingId, NotificationTypes type, string title, string message, decimal? refundAmount = null, bool includeRefund = false)
        {
            ValidateId(bookingId, nameof(bookingId), "BookingId");
            var booking = await _bookingRepository.GetByIdAsync(bookingId) ?? throw new KeyNotFoundException($"Booking '{bookingId}' was not found");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = booking.UserId,
                BookingId = booking.Id,
                Title = title,
                Message = includeRefund ? message + BuildRefundSentence(booking, refundAmount) : message,
                Type = type
            });
        }

        public Task NotifyPaymentCompletedAsync(Guid paymentId)
        {
            return PaymentNotificationAsync(paymentId, NotificationTypes.PaymentSucceeded, "Payment completed", "Your booking payment has been completed successfully");
        }

        public Task NotifyPaymentFailedAsync(Guid paymentId)
        {
            return PaymentNotificationAsync(paymentId, NotificationTypes.PaymentFailed, "Payment failed", "Your booking payment has failed. Please try again");
        }

        private async Task PaymentNotificationAsync(Guid paymentId, NotificationTypes type, string title, string message)
        {
            ValidateId(paymentId, nameof(paymentId), "PaymentId");
            var payment = await _paymentRepository.GetByIdAsync(paymentId) ?? throw new KeyNotFoundException($"Payment '{paymentId}' was not found");
            var booking = payment.Booking ?? throw new InvalidOperationException("Payment is not linked to a booking");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = booking.UserId,
                BookingId = payment.BookingId,
                Title = title,
                Message = message,
                Type = type
            });
        }

        public Task NotifyRefundCompletedAsync(Guid refundId)
        {
            return RefundNotificationAsync(refundId, NotificationTypes.RefundProcessed, "Refund processed", "Your refund has been processed successfully");
        }

        public Task NotifyRefundFailedAsync(Guid refundId)
        {
            return RefundNotificationAsync(refundId, NotificationTypes.RefundFailed, "Refund failed", "Your refund has failed. Please contact support");
        }

        private async Task RefundNotificationAsync(Guid refundId, NotificationTypes type, string title, string message)
        {
            ValidateId(refundId, nameof(refundId), "RefundId");
            var refund = await _refundRepository.GetByIdAsync(refundId) ?? throw new KeyNotFoundException($"Refund '{refundId}' was not found");
            var booking = refund.Payment?.Booking ?? throw new InvalidOperationException("Refund payment is not linked to a booking");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = booking.UserId,
                BookingId = booking.Id,
                Title = title,
                Message = message,
                Type = type
            });
        }

        public Task NotifyRecoveryOptionsAvailableAsync(Guid recoveryId)
        {
            return NotifyRecoveryAsync(recoveryId, NotificationTypes.RecoveryOptionsAvailable, "Recovery options available", "Replacement booking options are available for your booking");
        }

        public Task NotifyRecoveryAcceptedAsync(Guid recoveryId)
        {
            return NotifyRecoveryAsync(recoveryId, NotificationTypes.RecoveryAccepted, "Recovery accepted", "Your booking recovery option has been accepted");
        }

        public Task NotifyRecoveryRejectedAsync(Guid recoveryId, decimal? refundAmount = null)
        {
            return NotifyRecoveryAsync(recoveryId, NotificationTypes.RecoveryRejected, "Recovery rejected", "You rejected the replacement options, so your booking has been cancelled", refundAmount, includeRefund: true);
        }

        public Task NotifyRecoveryExpiredAsync(Guid recoveryId, decimal? refundAmount = null)
        {
            return NotifyRecoveryAsync(recoveryId, NotificationTypes.RecoveryExpired, "Recovery expired", "No replacement option was selected before the booking start time, so your booking has been cancelled", refundAmount, includeRefund: true);
        }

        private async Task NotifyRecoveryAsync(Guid recoveryId, NotificationTypes type, string title, string message, decimal? refundAmount = null, bool includeRefund = false)
        {
            ValidateId(recoveryId, nameof(recoveryId), "RecoveryId");
            var recovery = await _bookingRecoveryRepository.GetByIdAsync(recoveryId) ?? throw new KeyNotFoundException($"Recovery '{recoveryId}' was not found");
            var booking = recovery.Booking ?? throw new InvalidOperationException("Recovery is not linked to a booking");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = booking.UserId,
                BookingId = booking.Id,
                RecoveryId = recovery.Id,
                Title = title,
                Message = includeRefund ? message + BuildRefundSentence(booking, refundAmount) : message,
                Type = type
            });
        }

        public async Task NotifySportCenterSuspendedAsync(Guid sportCenterId)
        {
            ValidateId(sportCenterId, nameof(sportCenterId), "SportCenterId");
            var sportCenter = await _sportCenterRepository.GetByIdForAdminAsync(sportCenterId) ?? throw new KeyNotFoundException($"Sport center '{sportCenterId}' was not found");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = sportCenter.OwnerId,
                Title = "Sport center suspended",
                Message = $"Your sport center '{sportCenter.CenterName}' has been suspended.",
                Type = NotificationTypes.SportCenterSuspended
            });
        }
        public async Task NotifySportCenterReactivatedAsync(Guid sportCenterId)
        {
            ValidateId(sportCenterId, nameof(sportCenterId), "SportCenterId");
            var sportCenter = await _sportCenterRepository.GetByIdForAdminAsync(sportCenterId) ?? throw new KeyNotFoundException($"Sport center '{sportCenterId}' was not found");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = sportCenter.OwnerId,
                Title = "Sport center reactivated",
                Message = $"Your sport center '{sportCenter.CenterName}' has been reactivated",
                Type = NotificationTypes.SportCenterReactivated
            });
        }

        public async Task NotifyOwnerApprovedAsync(Guid userId)
        {
            ValidateUserId(userId);
            var user = await _userRepository.GetByIdAsync(userId) ?? throw new KeyNotFoundException($"User '{userId}' was not found");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = user.Id,
                Title = "Owner account approved",
                Message = "Your owner account has been approved",
                Type = NotificationTypes.OwnerApproved
            });
        }

        public async Task NotifyOwnerRejectedAsync(Guid userId, string rejectionReason)
        {
            ValidateUserId(userId);
            var user = await _userRepository.GetByIdAsync(userId) ?? throw new KeyNotFoundException($"User '{userId}' was not found");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = user.Id,
                Title = "Owner account rejected",
                Message = $"Your owner account has been rejected. Reason: {rejectionReason}",
                Type = NotificationTypes.OwnerRejected
            });
        }

        private const string PaidAtVenueRefundSentence = " This booking was paid at the venue. Please contact the sport center to get your cash payment back according to the cancellation policy";

        private static string BuildRefundSentence(Bookings booking, decimal? refundAmount)
        {
            var onlineRefund = refundAmount > 0m ? $" A refund of {FormatMoney(refundAmount!.Value)} is being returned to your original payment method" : string.Empty;
            if (booking.PaidAtVenue)
                return onlineRefund + PaidAtVenueRefundSentence;
            if (refundAmount is null)
                return string.Empty;
            return refundAmount.Value > 0m ? onlineRefund : " No refund applies to this booking";
        }

        private static string FormatMoney(decimal amount) => decimal.Floor(amount).ToString("#,0", CultureInfo.InvariantCulture) + " VND";

        private static void ValidateId(Guid id, string parameterName, string displayName)
        {
            if (id == Guid.Empty)
                throw new ArgumentException($"{displayName} is required.", parameterName);
        }

        private static NotificationDto MapToDto(Notifications notification)
        {
            return new NotificationDto
            {
                Id = notification.Id,
                Title = notification.Title,
                Message = notification.Description ?? string.Empty,
                Type = (NotificationTypes)notification.Type,
                BookingId = notification.BookingId,
                RecoveryId = notification.RecoveryId,
                IsRead = notification.IsRead,
                CreatedAt = notification.CreatedAt
            };
        }

        private static void ValidateUserId(Guid userId)
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("UserId is required", nameof(userId));
        }
    }
}
