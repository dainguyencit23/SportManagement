using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class Field
{
    public Guid Id { get; set; }

    public Guid SportCenterId { get; set; }

    public string? FieldName { get; set; }

    public string? FieldType { get; set; }

    public decimal? PricePerSlot { get; set; }

    public int? Status { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    public virtual ICollection<RecoveryOption> RecoveryOptions { get; set; } = new List<RecoveryOption>();

    public virtual SportCenter SportCenter { get; set; } = null!;
}
