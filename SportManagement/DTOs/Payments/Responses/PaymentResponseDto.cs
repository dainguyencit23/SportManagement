using SportManagement.Models;

namespace SportManagement.DTOs.Payments.Responses
{
    public class PaymentResponseDto
    {
        public Guid Id { get; set; }
        public Guid BookingId { get; set; }
        public double Amount { get; set; }
        public PaymentMethod? PaymentMethod { get; set; }
        public PaymentStatus Status { get; set; }
        public DateTime? PaidAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}

