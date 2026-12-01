using SportManagement.Models;

namespace SportManagement.DTOs.Refunds.Responses;

/// <summary>Read-only details for a refund and its review and gateway outcomes.</summary>
public sealed class RefundDetailDto
{
    /// <summary>Gets or sets the refund identifier.</summary>
    public Guid RefundId { get; set; }

    /// <summary>Gets or sets the associated booking identifier.</summary>
    public Guid BookingId { get; set; }

    /// <summary>Gets or sets the associated payment identifier.</summary>
    public Guid PaymentId { get; set; }

    /// <summary>Gets or sets the whole-VND refund amount.</summary>
    public decimal Amount { get; set; }

    /// <summary>Gets or sets the human-readable reason.</summary>
    public string? Reason { get; set; }

    /// <summary>Gets or sets the refund state.</summary>
    public RefundStatus Status { get; set; }

    /// <summary>Gets or sets the request creation time.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the gateway transaction number associated with the refund.</summary>
    public string? GatewayTransactionNo { get; set; }

    /// <summary>Gets or sets the latest gateway response code.</summary>
    public string? GatewayResponseCode { get; set; }

    /// <summary>Gets or sets the reviewing owner identifier, when reviewed.</summary>
    public Guid? ReviewedBy { get; set; }

    /// <summary>Gets or sets the review time.</summary>
    public DateTime? ReviewedAt { get; set; }

    /// <summary>Gets or sets the rejection reason.</summary>
    public string? RejectReason { get; set; }

    /// <summary>Gets or sets the completion time.</summary>
    public DateTime? RefundedAt { get; set; }
}