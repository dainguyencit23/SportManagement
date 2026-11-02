using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class RecoveryOption
{
    public Guid Id { get; set; }

    public Guid RecoveryId { get; set; }

    public Guid FieldId { get; set; }

    public DateTime? BookingDate { get; set; }

    public decimal? Price { get; set; }

    public decimal? PriceDifference { get; set; }

    public int? Score { get; set; }

    public int? Status { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual Field Field { get; set; } = null!;

    public virtual BookingRecovery Recovery { get; set; } = null!;
}
