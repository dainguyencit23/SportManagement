using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Refunds.Requests
{
    // ADDED: Owner refund approval request.
    public class ApproveRefundDto
    {
        [Required(ErrorMessage = "RefundId is required")]
        public Guid RefundId { get; set; }
        [Required(ErrorMessage = "OwnerId is required")]
        public Guid OwnerId { get; set; }
    }
}
