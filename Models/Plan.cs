using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class Plan
{
    public int PlanId { get; set; }

    public int ConnectionTypeId { get; set; }

    public string PlanName { get; set; } = null!;

    public string BillingMode { get; set; } = null!;

    public decimal BaseRate { get; set; }

    public decimal? LocalCallRate { get; set; }

    public decimal? StdCallRate { get; set; }

    public bool IsActive { get; set; }

    public virtual ConnectionType ConnectionType { get; set; } = null!;

    public virtual ICollection<Connection> Connections { get; set; } = new List<Connection>();

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
}
