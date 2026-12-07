using SportManagement.Models;

namespace SportManagement.Services.Implements
{
    internal static class RecoveryRules
    {
        public const string RecoveryCancellationPrefix = "[Recovery] ";
        public const string RecoveryExpiredCancellationReason = RecoveryCancellationPrefix + "Recovery offer expired";
        public const string RecoveryRejectedCancellationPrefix = RecoveryCancellationPrefix + "Recovery rejected by player";
        public static readonly BookingStatus[] BlockingStatuses = { BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.RecoveryRequired };
        public static readonly BookingStatus[] RecoverableStatuses = { BookingStatus.Confirmed, BookingStatus.RecoveryRequired };
        public static readonly BookingRecoveryStatus[] OpenStatuses =
        {
            BookingRecoveryStatus.Pending,
            BookingRecoveryStatus.OptionsAvailable,
            BookingRecoveryStatus.AwaitingUserConfirmation
        };
        public static bool IsOpen(BookingRecoveries recovery) => OpenStatuses.Contains(recovery.Status);
        public static DateOnly GetBookingDate(Bookings booking) => booking.BookingDate ?? throw new InvalidOperationException("Booking has no booking date");
        public static DateTime GetBookingStart(Bookings booking)
        {
            var starts = booking.BookingSlots
                .Where(s => s.Slot?.StartTime != null)
                .Select(s => s.Slot!.StartTime!.Value)
                .ToList();
            if (starts.Count == 0)
                throw new InvalidOperationException("Booking slots have no start time");
            return GetBookingDate(booking).ToDateTime(starts.Min());
        }

        public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
    }
}
