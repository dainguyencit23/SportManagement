using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class Payment
{
    public Guid Id { get; set; }

    public Guid BookingId { get; set; }

    public decimal? Amount { get; set; }

    public int? PaymentMethod { get; set; }

    public int? Status { get; set; }

    public DateTime? PaidAt { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;
}
