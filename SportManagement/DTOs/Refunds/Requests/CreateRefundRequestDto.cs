using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Refunds.Requests;

/// <summary>Identifies the business event that initiated a refund.</summary>
public enum RefundInitiatorType
{
    /// <summary>The player cancelled the booking.</summary>
    PlayerCancellation = 1,

    /// <summary>An incident requires a refund.</summary>
    Incident = 2,

    /// <summary>The court was closed.</summary>
    CourtClosure = 3,

    /// <summary>A booking recovery requires a refund.</summary>
    Recovery = 4,

    /// <summary>The player did not show up.</summary>
    NoShow = 5,

    /// <summary>The sport-center owner cancelled the booking.</summary>
    OwnerCancellation = 6,

    /// <summary>The sport-center owner rejected the booking.</summary>
    OwnerRejection = 7,

    /// <summary>A successful payment arrived after the booking was cancelled or expired.</summary>
    LatePayment = 8
}

/// <summary>Describes a booking refund request whose amount is calculated by the service.</summary>
public sealed class CreateRefundRequestDto
{
    /// <summary>Gets or sets the booking identifier.</summary>
    [Required]
    public Guid BookingId { get; set; }

    /// <summary>Gets or sets the player-cancellation or system initiator type.</summary>
    [EnumDataType(typeof(RefundInitiatorType))]
    public RefundInitiatorType InitiatorType { get; set; }

    /// <summary>Gets or sets an optional reason of up to 450 characters.</summary>
    [StringLength(450)]
    public string? Reason { get; set; }

    // ADDED: Lets a recovery refund only the price difference (Figure 27); ignored for every other initiator type.
    /// <summary>Gets or sets an explicit amount for a Recovery refund; null refunds the whole net paid amount.</summary>
    [Range(typeof(decimal), "0.01", "79228162514264337593543950335")]
    public decimal? Amount { get; set; }
}