using SportManagement.Models;

namespace SportManagement.DTOs.Payments.Responses
{
    public class PaymentResultDto
    {
        public bool IsSuccess { get; set; }
        public Guid? PaymentId { get; set; }
        public PaymentStatus Status { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}

