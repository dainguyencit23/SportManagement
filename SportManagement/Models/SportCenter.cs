using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class SportCenter
{
    public Guid Id { get; set; }

    public Guid OwnerId { get; set; }

    public string? CenterName { get; set; }

    public string? Address { get; set; }

    public string? Description { get; set; }

    public int? Status { get; set; }

    public DateTime? CreatedAt { get; set; }

    public virtual ICollection<FavoriteSportCenter> FavoriteSportCenters { get; set; } = new List<FavoriteSportCenter>();

    public virtual ICollection<Field> Fields { get; set; } = new List<Field>();

    public virtual User Owner { get; set; } = null!;

    public virtual ICollection<Review> Reviews { get; set; } = new List<Review>();

    public virtual ICollection<SportCenterImage> SportCenterImages { get; set; } = new List<SportCenterImage>();
}
