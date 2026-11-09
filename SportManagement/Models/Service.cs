using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class Service
{
    public Guid Id { get; set; }

    public string? ServiceName { get; set; }

    public decimal? Price { get; set; }

    public string? Type { get; set; }

    public string? Description { get; set; }

    public int? Status { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual ICollection<BookingService> BookingServices { get; set; } = new List<BookingService>();
}
