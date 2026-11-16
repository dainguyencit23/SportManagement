using System.ComponentModel.DataAnnotations;
using SportManagement.Models;

namespace SportManagement.DTOs.Payments.Requests
{
    public class CreatePaymentDto
    {
        [Required]
        public Guid BookingId { get; set; }
        [Range(0, double.MaxValue)]
        public double Amount { get; set; }
        public PaymentMethod? PaymentMethod { get; set; }
    }
}

