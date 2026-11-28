using System.ComponentModel.DataAnnotations;
using SportManagement.Models;

namespace SportManagement.DTOs.Payments.Requests
{
    public class CreatePaymentDto
    {
        [Required]
        public Guid BookingId { get; set; }
        [Range(typeof(decimal), "0", "9999999999999.99",
            ParseLimitsInInvariantCulture = true,
            ConvertValueInInvariantCulture = true)]
        public decimal Amount { get; set; }
        public PaymentMethod? PaymentMethod { get; set; }
    }
}

