using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class UsageRecord
{
    public int UsageId { get; set; }

    public string AccountId { get; set; } = null!;

    public DateOnly UsageMonth { get; set; }

    public decimal HoursUsed { get; set; }

    public int LocalMinutes { get; set; }

    public int StdMinutes { get; set; }

    public virtual Connection Account { get; set; } = null!;
}
