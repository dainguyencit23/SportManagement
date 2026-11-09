using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class BookingSlot
{
    public Guid BookingId { get; set; }

    public Guid SlotId { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual TimeSlot Slot { get; set; } = null!;
}
