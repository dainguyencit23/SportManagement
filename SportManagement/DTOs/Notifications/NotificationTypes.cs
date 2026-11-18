namespace SportManagement.DTOs.Notifications
{
    public enum NotificationTypes
    {
        General = 1,
        BookingCreated = 2,
        BookingConfirmed = 3,
        BookingCancelled = 4,
        BookingCompleted = 5,

        PaymentSucceeded = 6,
        PaymentFailed = 7,
        RefundProcessed = 8,

        RecoveryCreated = 9,
        RecoveryOptionsAvailable = 10,
        RecoveryAccepted = 11,
        RecoveryRejected = 12,
        RecoveryExpired = 13,
        LoginSucceeded = 14
    }
}
