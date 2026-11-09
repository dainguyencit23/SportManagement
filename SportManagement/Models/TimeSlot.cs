using System;
using System.Collections.Generic;

namespace SportManagement.Models;

public partial class TimeSlot
{
    public Guid Id { get; set; }

    public TimeOnly? StartTime { get; set; }

    public TimeOnly? EndTime { get; set; }
}
