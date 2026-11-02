using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class BookingRecovery
{
    public Guid Id { get; set; }

    public Guid BookingId { get; set; }

    public string? Reason { get; set; }

    public int? Status { get; set; }

    public DateTime? CreatedAt { get; set; }

    public DateTime? ExpiresAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual ICollection<RecoveryOption> RecoveryOptions { get; set; } = new List<RecoveryOption>();
}
