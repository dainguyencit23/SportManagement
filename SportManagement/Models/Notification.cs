using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class Notification
{
    public Guid Id { get; set; }

    public string? Title { get; set; }

    public string? Description { get; set; }

    public Guid UserId { get; set; }

    public Guid BookingId { get; set; }

    public bool? IsRead { get; set; }

    public int? Status { get; set; }

    public int? CreatedAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual User User { get; set; } = null!;
}
