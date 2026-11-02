using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class Review
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SportCenterId { get; set; }

    public Guid BookingId { get; set; }

    public decimal? Rating { get; set; }

    public string? Comment { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual SportCenter SportCenter { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}
