using SportManagement.Models;

namespace SportManagement.Services.Implements
{
    /// <summary>
    /// Rules and pure functions shared by the recovery services (stateless, no DI dependencies).
    /// </summary>
    internal static class RecoveryRules
    {
        public const string RecoveryCancellationPrefix = "[Recovery] ";
        public const string RecoveryExpiredCancellationReason =
            RecoveryCancellationPrefix + "Recovery offer expired";
        public const string RecoveryRejectedCancellationPrefix =
            RecoveryCancellationPrefix + "Recovery rejected by player";

        // Booking statuses that occupy a slot. RecoveryRequired keeps the slot until it is recovered or cancelled.
        // If the business rules say RecoveryRequired releases the slot, remove it from this list.
        public static readonly BookingStatus[] BlockingStatuses =
            { BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.RecoveryRequired };

        // Bookings still active that the recovery flow may recover / cancel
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

        // Bookings.BookingDate is currently DateOnly?. If the team changes the type, only this function needs updating.
        public static DateOnly GetBookingDate(Bookings booking) =>
            booking.BookingDate ?? throw new InvalidOperationException("The booking has no booking date.");

        // Start time (local) = booking date + start time of the earliest slot (needs BookingSlots with Slot included)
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
