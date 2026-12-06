using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Refunds.Requests;

public enum RefundInitiatorType
{
    PlayerCancellation = 1,

    Incident = 2,
    CourtClosure = 3,
    Recovery = 4,
    NoShow = 5,
    OwnerCancellation = 6,
    OwnerRejection = 7,
    LatePayment = 8
}
public sealed class CreateRefundRequestDto
{
    [Required]
    public Guid BookingId { get; set; }
    [EnumDataType(typeof(RefundInitiatorType))]
    public RefundInitiatorType InitiatorType { get; set; }
    [StringLength(450)]
    public string? Reason { get; set; }
    [Range(typeof(decimal), "0.01", "79228162514264337593543950335")]
    public decimal? Amount { get; set; }
}