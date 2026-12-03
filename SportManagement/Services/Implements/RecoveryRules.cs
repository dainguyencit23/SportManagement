using SportManagement.Models;

namespace SportManagement.Services.Implements
{
    /// <summary>
    /// Quy tắc và hàm thuần dùng chung cho các service recovery (không có trạng thái, không phụ thuộc DI).
    /// </summary>
    internal static class RecoveryRules
    {
        public const string RecoveryCancellationPrefix = "[Recovery] ";
        public const string RecoveryExpiredCancellationReason =
            RecoveryCancellationPrefix + "Recovery offer expired";
        public const string RecoveryRejectedCancellationPrefix =
            RecoveryCancellationPrefix + "Recovery rejected by player";

        // Trạng thái booking đang chiếm slot. RecoveryRequired vẫn giữ slot cho tới khi được phục hồi hoặc hủy.
        // Nếu quy tắc nghiệp vụ nói RecoveryRequired đã nhả slot thì bỏ nó khỏi danh sách này.
        public static readonly BookingStatus[] BlockingStatuses =
            { BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.RecoveryRequired };

        // Booking còn hiệu lực và có thể được phục hồi / hủy bởi luồng recovery
        public static readonly BookingStatus[] RecoverableStatuses =
            { BookingStatus.Confirmed, BookingStatus.RecoveryRequired };

        public static readonly BookingRecoveryStatus[] OpenStatuses =
        {
            BookingRecoveryStatus.Pending,
            BookingRecoveryStatus.OptionsAvailable,
            BookingRecoveryStatus.AwaitingUserConfirmation
        };

        public static bool IsOpen(BookingRecoveries recovery) =>
            OpenStatuses.Contains(recovery.Status);

        // Bookings.BookingDate hiện là DateOnly?. Nếu nhóm đổi kiểu thì chỉ cần sửa hàm này.
        public static DateOnly GetBookingDate(Bookings booking) =>
            booking.BookingDate ?? throw new InvalidOperationException("The booking has no booking date.");

        // Giờ bắt đầu (giờ địa phương) = ngày đặt + giờ bắt đầu của slot sớm nhất (cần BookingSlots đã Include Slot)
        public static DateTime GetBookingStart(Bookings booking)
        {
            var starts = booking.BookingSlots
                .Where(s => s.Slot?.StartTime != null)
                .Select(s => s.Slot!.StartTime!.Value)
                .ToList();

            if (starts.Count == 0)
                throw new InvalidOperationException("The booking slots have no start time.");

            return GetBookingDate(booking).ToDateTime(starts.Min());
        }

        public static decimal Round(decimal value) =>
            Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
