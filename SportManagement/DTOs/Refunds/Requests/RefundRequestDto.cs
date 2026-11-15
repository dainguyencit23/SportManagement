using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Refunds.Requests
{
    public class RefundRequestDto
    {
        [Required]
        public Guid PaymentId { get; set; }
        [Range(0, double.MaxValue)]
        public double? Amount { get; set; }
        public string? Reason { get; set; }
    }
}

