using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.DTOs.Fields.Requests;
using SportManagement.DTOs.Fields.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
using static SportManagement.Services.Implements.RecoveryRules;

namespace SportManagement.Services.Implements
{
    /// Phần dùng chung của hai service recovery: đóng recovery quá hạn, nhả claim, hoàn tiền, gửi thông báo an toàn.
    /// Tách riêng vì cả BookingRecoveryService (job hết hạn, hủy khi không có sân thay thế) và
    /// RecoveryOptionService (Accept gặp offer hết hạn, hoàn tiền bù khi đổi sân thất bại) cần các thao tác này,
    /// mà hai service đó không được phụ thuộc vòng vào nhau.
    public class RecoveryClosureService : IRecoveryClosureService
    {
        private readonly IBookingRecoveryRepository _recoveryRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly INotificationService _notificationService;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IRefundService _refundService;
        private readonly RecoverySettings _settings;
        private readonly ILogger<RecoveryClosureService> _logger;

        public RecoveryClosureService(
            IBookingRecoveryRepository recoveryRepository,
            IBookingRepository bookingRepository,
            IUnitOfWork unitOfWork,
            INotificationService notificationService,
            IRefundService refundService,
            IOptions<RecoverySettings> settings,
            ILogger<RecoveryClosureService> logger)
        {
            _recoveryRepository = recoveryRepository;
            _bookingRepository = bookingRepository;
            _unitOfWork = unitOfWork;
            _notificationService = notificationService;
            _refundService = refundService;
            _settings = settings.Value;
            _logger = logger;
        }

        public async Task ReleaseClaimAsync(Guid recoveryId, Guid? selectedOptionId = null)
        {
            try
            {
                var released = await _unitOfWork.ExecuteInTransactionAsync(async () =>
                {
                    if (!await _recoveryRepository.TryTransitionAsync(
                            recoveryId,
                            new[] { BookingRecoveryStatus.AwaitingUserConfirmation },
                            BookingRecoveryStatus.OptionsAvailable,
                            resolvedAt: null))
                    {
                        return false;
                    }

                    if (selectedOptionId.HasValue)
                    {
                        await _recoveryRepository.SetOptionsStatusAsync(
                            recoveryId, RecoveryOptionStatus.Selected, RecoveryOptionStatus.Available);
                    }

                    return true;
                });

                if (!released)
                    return;

                // Trong lúc xử lý, offer có thể đã quá hạn: không để nó nằm ở OptionsAvailable chờ job,
                // đóng ngay bằng đúng logic hết hạn (idempotent, cạnh tranh an toàn với job).
                var recovery = await _recoveryRepository.GetByIdAsync(recoveryId);

                if (recovery?.ExpiresAt != null && recovery.ExpiresAt.Value <= DateTime.UtcNow)
                    await ExpireRecoveryAsync(recoveryId);
            }
            catch (Exception ex)
            {
                // Nếu nhả claim lỗi, job hết hạn sẽ xử lý recovery treo sau StaleClaimMinutes
                _logger.LogError(ex, "Failed to release the claim of recovery {RecoveryId}", recoveryId);
            }
        }

        public async Task<bool> CloseForBookingAsync(Guid bookingId)
        {
            if (bookingId == Guid.Empty)
                throw new ArgumentException("BookingId is required.", nameof(bookingId));

            var recovery = await _recoveryRepository.GetByBookingIdAsync(bookingId);
            if (recovery == null)
                return false;

            return await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                if (await _recoveryRepository.HasUnresolvedPaymentsAsync(recovery.Id))
                    return false;

                if (!await _recoveryRepository.TryTransitionAsync(
                        recovery.Id,
                        new[]
                        {
                            BookingRecoveryStatus.Pending,
                            BookingRecoveryStatus.OptionsAvailable,
                            BookingRecoveryStatus.AwaitingUserConfirmation,
                            BookingRecoveryStatus.Failed
                        },
                        BookingRecoveryStatus.Rejected,
                        DateTime.UtcNow))
                {
                    return false;
                }

                await ExpireOptionsAsync(recovery.Id);
                return true;
            });
        }

        // Logic hết hạn dùng chung cho job và Accept. Idempotent: chuyển trạng thái bằng UPDATE có điều kiện,
        // nên hai worker cùng chạy chỉ một bên thắng và chỉ bên đó hủy booking / hoàn tiền.
        public async Task<bool> ExpireRecoveryAsync(Guid recoveryId)
        {
            var nowUtc = DateTime.UtcNow;
            var recovery = await _recoveryRepository.GetByIdAsync(recoveryId);

            if (recovery == null)
                return false;

            BookingRecoveryStatus[] from;
            var limit = nowUtc;

            if (recovery.Status == BookingRecoveryStatus.Failed)
            {
                if (await _recoveryRepository.HasUnresolvedPaymentsAsync(recoveryId))
                    return false;

                from = new[] { BookingRecoveryStatus.Failed };
            }
            else if (IsOpen(recovery) && recovery.ExpiresAt.HasValue)
            {
                // Recovery đang AwaitingUserConfirmation là Player đang thanh toán / đổi sân: chỉ động vào
                // khi nó đã treo quá StaleClaimMinutes sau hạn.
                var staleClaim = recovery.Status == BookingRecoveryStatus.AwaitingUserConfirmation;
                limit = staleClaim ? nowUtc.AddMinutes(-Math.Max(1, _settings.StaleClaimMinutes)) : nowUtc;

                if (recovery.ExpiresAt.Value > limit)
                    return false;

                if (staleClaim)
                {
                    // Đóng băng bằng trạng thái Failed (= cần đối soát): từ đây Accept đang treo không thể hoàn tất
                    // swap (swap cần Awaiting), và recovery KHÔNG biến mất khỏi job cho tới khi khoản thu được xử lý.
                    if (!await _recoveryRepository.TryTransitionAsync(
                            recoveryId,
                            new[] { BookingRecoveryStatus.AwaitingUserConfirmation },
                            BookingRecoveryStatus.Failed,
                            resolvedAt: null,
                            expiresAtOnOrBefore: limit))
                    {
                        return false;
                    }

                    if (await _recoveryRepository.HasUnresolvedPaymentsAsync(recoveryId))
                        return false;

                    from = new[] { BookingRecoveryStatus.Failed };
                    limit = nowUtc;
                }
                else
                {
                    from = new[] { BookingRecoveryStatus.Pending, BookingRecoveryStatus.OptionsAvailable };
                }
            }
            else
            {
                return false;
            }

            var bookingId = recovery.BookingId;
            var booking = await _bookingRepository.GetByIdAsync(bookingId);

            // Chỉ hủy booking còn đang hiệu lực. Booking đã hủy / hoàn thành ở nơi khác thì chỉ đóng recovery
            var cancelBooking = booking != null && RecoverableStatuses.Contains(booking.Status);
            var cancelled = false;

            var reason = RecoveryExpiredCancellationReason;

            var expired = await _unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                if (!await _recoveryRepository.TryTransitionAsync(
                        recoveryId, from, BookingRecoveryStatus.Expired, nowUtc, expiresAtOnOrBefore: limit))
                {
                    return false; // luồng khác (Accept / worker khác) đã xử lý
                }

                await ExpireOptionsAsync(recoveryId);

                if (cancelBooking)
                    cancelled = await _bookingRepository.TryCancelAsync(bookingId, RecoverableStatuses, reason, nowUtc);

                return true;
            });

            if (!expired)
                return false;

            if (cancelled)
            {
                // Hoàn tiền không phụ thuộc việc gửi thông báo thành công
                await TrySendNotificationAsync(
                    () => _notificationService.NotifyRecoveryExpiredAsync(recoveryId),
                    "recovery expired", recoveryId);

                await RefundNetPaidAsync(bookingId, reason);
            }
            else if (booking != null)
            {
                // Booking đã bị hủy ở luồng khác. Không tự hoàn tiền vì chính sách hoàn của luồng đó
                await WarnIfNotRefundedAsync(bookingId, booking.Status);
            }

            return true;
        }


        public async Task<bool> RefundNetPaidAsync(Guid bookingId, string reason)
        {
            try
            {
                var net = await _refundService.GetNetPaidAsync(bookingId);

                if (net > 0m)
                    return await RefundAsync(bookingId, net, reason, $"recovery-cancel:{bookingId}");

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex,
                    "Failed to calculate/refund the net paid amount of cancelled booking {BookingId}. Manual refund required.",
                    bookingId);
                return false;
            }
        }

        private async Task WarnIfNotRefundedAsync(Guid bookingId, BookingStatus status)
        {
            if (status != BookingStatus.Cancelled && status != BookingStatus.Expired)
                return;

            try
            {
                var net = await _refundService.GetNetPaidAsync(bookingId);

                if (net > 0m)
                {
                    _logger.LogWarning(
                        "Booking {BookingId} was cancelled elsewhere while a recovery was open and still has {Amount} " +
                        "net paid (not refunded). Check the cancellation refund policy.",
                        bookingId, net);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not check the net paid amount of booking {BookingId}.", bookingId);
            }
        }

        // RefundService giữ trạng thái và idempotency của từng refund; lỗi hoàn tiền không làm hỏng nghiệp vụ.
        public Task<bool> RefundAsync(Guid bookingId, decimal amount, string reason, string idempotencyKey) =>
            TryRefundSafelyAsync(
                () => _refundService.CreateRecoveryRefundAsync(bookingId, amount, reason, idempotencyKey),
                amount, "booking", bookingId);

        public Task<bool> RefundPaymentAsync(Guid paymentId, decimal amount, string reason, string idempotencyKey) =>
            TryRefundSafelyAsync(
                () => _refundService.CreateRecoveryPaymentRefundAsync(
                    paymentId, amount, reason, idempotencyKey),
                amount, "recovery payment", paymentId);

        // Thông báo là việc phụ: không được làm hỏng hay chặn nghiệp vụ đã hoàn tất
        public Task<bool> TrySendNotificationAsync(Func<Task> send, string what, Guid id) =>
            ServiceExecutionHelpers.TrySendNotificationAsync(
                _logger, send, what, "recovery", id, LogLevel.Warning);

        private async Task<bool> TryRefundSafelyAsync(
            Func<Task<bool>> refund,
            decimal amount,
            string entityName,
            Guid entityId)
        {
            try
            {
                return await refund();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception,
                    "Refund of {Amount} for {EntityName} {EntityId} failed unexpectedly.",
                    amount, entityName, entityId);
                return false;
            }
        }

        private async Task ExpireOptionsAsync(Guid recoveryId)
        {
            await _recoveryRepository.SetOptionsStatusAsync(
                recoveryId, RecoveryOptionStatus.Available, RecoveryOptionStatus.Expired);
            await _recoveryRepository.SetOptionsStatusAsync(
                recoveryId, RecoveryOptionStatus.Selected, RecoveryOptionStatus.Expired);
        }
    }
}
