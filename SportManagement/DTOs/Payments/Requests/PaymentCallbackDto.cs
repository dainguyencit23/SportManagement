using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Payments.Requests;

public sealed class PaymentCallbackDto
{
    [Required]
    public Guid PaymentId { get; set; }
    [Required]
    public string TransactionReference { get; set; } = string.Empty;
    public bool IsSuccessful { get; set; }
}
