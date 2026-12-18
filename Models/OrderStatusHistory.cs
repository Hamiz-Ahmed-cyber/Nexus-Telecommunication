using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class OrderStatusHistory
{
    public int HistoryId { get; set; }

    public string OrderId { get; set; } = null!;

    public string? OldStatus { get; set; }

    public string NewStatus { get; set; } = null!;

    public int ChangedByUserId { get; set; }

    public DateTime ChangedAt { get; set; }

    public string? Remarks { get; set; }

    public virtual User ChangedByUser { get; set; } = null!;

    public virtual Order Order { get; set; } = null!;
}
