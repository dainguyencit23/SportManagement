using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Refunds.Requests
{
    public class RefundRequestDto
    {
        [Required]
        public Guid PaymentId { get; set; }
        [Range(typeof(decimal), "0", "9999999999999.99",
            ParseLimitsInInvariantCulture = true,
            ConvertValueInInvariantCulture = true)]
        public decimal? Amount { get; set; }
        public string? Reason { get; set; }
    }
}

