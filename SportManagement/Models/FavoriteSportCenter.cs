using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class FavoriteSportCenter
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SportCenterId { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual SportCenter SportCenter { get; set; } = null!;
}
