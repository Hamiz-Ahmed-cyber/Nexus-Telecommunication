using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class Connection
{
    public string AccountId { get; set; } = null!;

    public string OrderId { get; set; } = null!;

    public int CustomerId { get; set; }

    public int PlanId { get; set; }

    public int? EquipmentId { get; set; }

    public int CityId { get; set; }

    public ConnectionStatus Status { get; set; }

    public DateTime ActivatedAt { get; set; }

    public DateTime? DeactivatedAt { get; set; }

    public virtual City City { get; set; } = null!;

    public virtual Customer Customer { get; set; } = null!;

    public virtual Equipment? Equipment { get; set; }

    public virtual ICollection<Invoice> Invoices { get; set; } = new List<Invoice>();

    public virtual Order Order { get; set; } = null!;

    public virtual Plan Plan { get; set; } = null!;

    public virtual ICollection<UsageRecord> UsageRecords { get; set; } = new List<UsageRecord>();
}
