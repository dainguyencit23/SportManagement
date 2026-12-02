using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Refunds.Requests
{
    // ADDED: Owner refund rejection request.
    public class RejectRefundDto
    {
        [Required(ErrorMessage = "RefundId is required")]
        public Guid RefundId { get; set; }
        [Required(ErrorMessage = "OwnerId is required")]
        public Guid OwnerId { get; set; }
        [Required]
        [StringLength(500)]
        public string RejectReason { get; set; } = string.Empty;
    }
}
