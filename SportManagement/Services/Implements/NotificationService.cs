using SportManagement.DTOs.Notifications.Requests;
using SportManagement.DTOs.Notifications.Responses;
using SportManagement.DTOs.Notifications;
using Microsoft.AspNetCore.SignalR;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
using SportManagement.Hubs;

namespace SportManagement.Services.Implements
{
    public class NotificationService : INotificationService
    {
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
                throw new ArgumentException("Title is required.", nameof(request));

            if (string.IsNullOrWhiteSpace(request.Message))
                throw new ArgumentException("Message is required.", nameof(request));

            if (!Enum.IsDefined(typeof(NotificationTypes), request.Type))
                throw new ArgumentException("Invalid notification type.", nameof(request));

            var notification = new Notifications
            {
                UserId = request.UserId,
                Title = request.Title.Trim(),
                Description = request.Message.Trim(),
                Type = (int)request.Type,
                BookingId = request.BookingId,
                RecoveryId = request.RecoveryId,
                Status = NotificationStatus.Sent
            };

            await _notificationRepository.AddAsync(notification);
            var notificationDto = MapToDto(notification);
            try
            {
                await _hubContext.Clients
                    .Group(notification.UserId.ToString())
                    .SendAsync("ReceiveNotification", notificationDto);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to send notification {NotificationId} to user {UserId}",
                    notification.Id,
                    notification.UserId
                );
            }

            return notificationDto;
        }

        public async Task<NotificationDto?> GetByIdAsync(Guid notificationId, Guid userId)
        {
            ValidateUserId(userId);

            if (notificationId == Guid.Empty)
                throw new ArgumentException("NotificationId is required.", nameof(notificationId));

            var notification = await _notificationRepository.GetByIdAsync(notificationId);
            if (notification == null || notification.UserId != userId)
                return null;

            return MapToDto(notification);
        }

        public async Task<NotificationListResponseDto> GetByUserIdAsync(
            Guid userId,
            int pageNumber,
            int pageSize)
        {
            ValidateUserId(userId);
            ValidatePagination(pageNumber, pageSize);

            var (items, totalCount, unreadCount) =
                await _notificationRepository.GetByUserIdAsync(userId, pageNumber, pageSize);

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
                throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number must be at least 1.");

            if (pageSize < 1)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be greater than 0.");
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
                throw new ArgumentException("NotificationId is required.", nameof(request));

            return await _notificationRepository.MarkAsReadAsync(
                request.NotificationId,
                userId);
        }

        public async Task<int> MarkAllAsReadAsync(Guid userId)
        {
            ValidateUserId(userId);
            return await _notificationRepository.MarkAllAsReadAsync(userId);
        }

        // Registration Notification
        public async Task NotifyRegistrationSucceededAsync(Guid userId)
        {
            ValidateUserId(userId);
            var user = await _userRepository.GetByIdAsync(userId)
                ?? throw new KeyNotFoundException($"User '{userId}' was not found.");

            await CreateAsync(new CreateNotificationDto
            {
                UserId = user.Id,
                Title = "Registration succeeded",
                Message = "You have registered successfully.",
                Type = NotificationTypes.RegistrationSucceeded
            });
        }

        // Booking Notifications
        public Task NotifyBookingCreatedAsync(Guid bookingId)
        {
            return NotifyBookingAsync(
                bookingId,
                NotificationTypes.BookingCreated,
                "Booking created",
                "Your booking has been created successfully.");
        }

        public Task NotifyBookingConfirmedAsync(Guid bookingId)
        {
            return NotifyBookingAsync(
                bookingId,
                NotificationTypes.BookingConfirmed,
                "Booking confirmed",
                "Your booking has been confirmed.");
        }

        public Task NotifyBookingCompletedAsync(Guid bookingId)
        {
            return NotifyBookingAsync(
                bookingId,
                NotificationTypes.BookingCompleted,
                "Booking completed",
                "Your booking has been completed.");
        }

        public Task NotifyBookingCancelledAsync(Guid bookingId)
        {
            return NotifyBookingAsync(
                bookingId,
                NotificationTypes.BookingCancelled,
                "Booking cancelled",
                "Your booking has been cancelled.");
        }

        public async Task NotifyBookingsCancelledBySuspensionAsync(IEnumerable<Guid> bookingIds)
        {
            var ids = bookingIds?.ToList();
            if (ids == null || ids.Count == 0)
                throw new ArgumentException("BookingIds cannot be null or empty.", nameof(bookingIds));

            foreach (var bookingId in ids)
            {
                try
                {
                    await NotifyBookingAsync(bookingId, NotificationTypes.BookingsCancelledBySuspension,
                        "Booking cancelled due to sport center suspension",
                        "Your booking has been cancelled due to the suspension of the sport center.");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Suspension notification failed for booking {BookingId}.", bookingId);
                }
            }
        }

        public async Task NotifyOwnerBookingCancelledAsync(Guid bookingId)
        {
            ValidateId(bookingId, nameof(bookingId), "BookingId");
            var booking = await _bookingRepository.GetByIdAsync(bookingId)
                ?? throw new KeyNotFoundException($"Booking '{bookingId}' was not found.");
            var sportCenter = booking.Field?.SportCenter
                ?? throw new KeyNotFoundException($"The sport center for booking '{bookingId}' was not found.");
            var owner = await _userRepository.GetByIdAsync(sportCenter.OwnerId)
                ?? throw new KeyNotFoundException($"Owner '{sportCenter.OwnerId}' was not found.");
            await CreateAsync(new CreateNotificationDto
            {
                UserId = owner.Id,
                BookingId = booking.Id,
                Title = "Booking cancelled",
                Message = "A booking has been cancelled.",
                Type = NotificationTypes.BookingCancelled
            });
        }

        public Task NotifyBookingNoShowAsync(Guid bookingId)
        {
            return NotifyBookingAsync(
                bookingId,
                NotificationTypes.BookingNoShow,
                "Booking no-show",
                "Your booking has been marked as a no-show.");
        }

        private async Task NotifyBookingAsync(
            Guid bookingId, NotificationTypes type, string title, string message)
        {
            ValidateId(bookingId, nameof(bookingId), "BookingId");
            var booking = await _bookingRepository.GetByIdAsync(bookingId)
                ?? throw new KeyNotFoundException($"Booking '{bookingId}' was not found.");

            await CreateAsync(new CreateNotificationDto
            {
                UserId = booking.UserId,
                BookingId = booking.Id,
                Title = title,
                Message = message,
                Type = type
            });
        }

        // Payment Notifications
        public Task NotifyPaymentCompletedAsync(Guid paymentId)
        {
            return PaymentNotificationAsync(
                paymentId,
                NotificationTypes.PaymentSucceeded,
                "Payment completed",
                "Your booking payment has been completed successfully.");
        }

        public Task NotifyPaymentFailedAsync(Guid paymentId)
        {
            return PaymentNotificationAsync(
                paymentId,
                NotificationTypes.PaymentFailed,
                "Payment failed",
                "Your booking payment has failed. Please try again.");
        }

        private async Task PaymentNotificationAsync(
            Guid paymentId, NotificationTypes type, string title, string message)
        {
            ValidateId(paymentId, nameof(paymentId), "PaymentId");
            var payment = await _paymentRepository.GetByIdAsync(paymentId)
                ?? throw new KeyNotFoundException($"Payment '{paymentId}' was not found.");

            var booking = payment.Booking
                ?? throw new InvalidOperationException("The payment is not linked to a booking.");

            await CreateAsync(new CreateNotificationDto
            {
                UserId = booking.UserId,
                BookingId = payment.BookingId,
                Title = title,
                Message = message,
                Type = type
            });
        }

        // Refund Notifications
        public Task NotifyRefundCompletedAsync(Guid refundId)
        {
            return RefundNotificationAsync(
                refundId,
                NotificationTypes.RefundProcessed,
                "Refund processed",
                "Your refund has been processed successfully.");
        }

        public Task NotifyRefundFailedAsync(Guid refundId)
        {
            return RefundNotificationAsync(
                refundId,
                NotificationTypes.RefundFailed,
                "Refund failed",
                "Your refund has failed. Please contact support.");
        }

        private async Task RefundNotificationAsync(
            Guid refundId, NotificationTypes type, string title, string message)
        {
            ValidateId(refundId, nameof(refundId), "RefundId");
            var refund = await _refundRepository.GetByIdAsync(refundId)
                ?? throw new KeyNotFoundException($"Refund '{refundId}' was not found.");

            var booking = refund.Payment?.Booking
                ?? throw new InvalidOperationException("The refund payment is not linked to a booking.");

            await CreateAsync(new CreateNotificationDto
            {
                UserId = booking.UserId,
                BookingId = booking.Id,
                Title = title,
                Message = message,
                Type = type
            });
        }

        // Recovery Notifications
        public Task NotifyRecoveryCreatedAsync(Guid recoveryId)
        {
            return NotifyRecoveryAsync(
                recoveryId,
                NotificationTypes.RecoveryCreated,
                "Recovery request created",
                "A recovery request has been created for your booking.");
        }

        public Task NotifyRecoveryOptionsAvailableAsync(Guid recoveryId)
        {
            return NotifyRecoveryAsync(
                recoveryId,
                NotificationTypes.RecoveryOptionsAvailable,
                "Recovery options available",
                "Replacement booking options are available for your booking.");
        }

        public async Task ResendRecoveryOptionsAvailableAsync(Guid recoveryId)
        {
            ValidateId(recoveryId, nameof(recoveryId), "RecoveryId");
            var notification = await _notificationRepository.GetLatestByRecoveryAndTypeAsync(
                recoveryId, (int)NotificationTypes.RecoveryOptionsAvailable);
            if (notification == null)
            {
                await NotifyRecoveryOptionsAvailableAsync(recoveryId);
                return;
            }

            try
            {
                await _hubContext.Clients
                    .Group(notification.UserId.ToString())
                    .SendAsync("ReceiveNotification", MapToDto(notification));
            }
            catch (Exception exception)
            {
                _logger.LogError(exception,
                    "Failed to resend recovery notification {NotificationId} to user {UserId}.",
                    notification.Id, notification.UserId);
                throw;
            }
        }

        public Task NotifyRecoveryAcceptedAsync(Guid recoveryId)
        {
            return NotifyRecoveryAsync(
                recoveryId,
                NotificationTypes.RecoveryAccepted,
                "Recovery accepted",
                "Your booking recovery option has been accepted.");
        }

        public Task NotifyRecoveryRejectedAsync(Guid recoveryId)
        {
            return NotifyRecoveryAsync(
                recoveryId,
                NotificationTypes.RecoveryRejected,
                "Recovery rejected",
                "Your booking recovery request has been rejected.");
        }

        public Task NotifyRecoveryExpiredAsync(Guid recoveryId)
        {
            return NotifyRecoveryAsync(
                recoveryId,
                NotificationTypes.RecoveryExpired,
                "Recovery expired",
                "Your booking recovery request has expired.");
        }

        private async Task NotifyRecoveryAsync(
            Guid recoveryId, NotificationTypes type, string title, string message)
        {
            ValidateId(recoveryId, nameof(recoveryId), "RecoveryId");
            var recovery = await _bookingRecoveryRepository.GetByIdAsync(recoveryId)
                ?? throw new KeyNotFoundException($"Recovery '{recoveryId}' was not found.");

            var booking = recovery.Booking
                ?? throw new InvalidOperationException("The recovery is not linked to a booking.");

            await CreateAsync(new CreateNotificationDto
            {
                UserId = booking.UserId,
                BookingId = booking.Id,
                RecoveryId = recovery.Id,
                Title = title,
                Message = message,
                Type = type
            });
        }

        public async Task NotifySportCenterSuspendedAsync(Guid sportCenterId)
        {
            ValidateId(sportCenterId, nameof(sportCenterId), "SportCenterId");
            var sportCenter = await _sportCenterRepository.GetByIdForAdminAsync(sportCenterId)
                ?? throw new KeyNotFoundException($"Sport center '{sportCenterId}' was not found.");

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
            var sportCenter = await _sportCenterRepository.GetByIdForAdminAsync(sportCenterId)
                ?? throw new KeyNotFoundException($"Sport center '{sportCenterId}' was not found.");

            await CreateAsync(new CreateNotificationDto
            {
                UserId = sportCenter.OwnerId,
                Title = "Sport center reactivated",
                Message = $"Your sport center '{sportCenter.CenterName}' has been reactivated.",
                Type = NotificationTypes.SportCenterReactivated
            });
        }

        // Owner approval notifications
        public async Task NotifyOwnerApprovedAsync(Guid userId)
        {
            ValidateUserId(userId);
            var user = await _userRepository.GetByIdAsync(userId)
                ?? throw new KeyNotFoundException($"User '{userId}' was not found.");

            await CreateAsync(new CreateNotificationDto
            {
                UserId = user.Id,
                Title = "Owner account approved",
                Message = "Your owner account has been approved.",
                Type = NotificationTypes.OwnerApproved
            });
        }

        public async Task NotifyOwnerRejectedAsync(Guid userId, string rejectionReason)
        {
            ValidateUserId(userId);
            var user = await _userRepository.GetByIdAsync(userId)
                ?? throw new KeyNotFoundException($"User '{userId}' was not found.");

            await CreateAsync(new CreateNotificationDto
            {
                UserId = user.Id,
                Title = "Owner account rejected",
                Message = $"Your owner account has been rejected. Reason: {rejectionReason}",
                Type = NotificationTypes.OwnerRejected
            });
        }

        // Feature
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
                throw new ArgumentException("UserId is required.", nameof(userId));
        }
    }
}
