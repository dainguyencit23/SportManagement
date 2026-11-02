using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class SportCenterImage
{
    public Guid Id { get; set; }

    public Guid SportCenterId { get; set; }

    public string? ImageUrl { get; set; }

    public virtual SportCenter SportCenter { get; set; } = null!;
}
