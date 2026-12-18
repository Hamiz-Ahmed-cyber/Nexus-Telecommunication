using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class ConnectionType
{
    public int ConnectionTypeId { get; set; }

    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public decimal SecurityDeposit { get; set; }

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual ICollection<Plan> Plans { get; set; } = new List<Plan>();
}
