using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class Order
{
    public string OrderId { get; set; } = null!;

    public int CustomerId { get; set; }

    public int ConnectionTypeId { get; set; }

    public int PlanId { get; set; }

    public int? OutletId { get; set; }

    public int? PlacedByEmployeeId { get; set; }

    public string InstallationAddress { get; set; } = null!;

    public int NumberOfConnections { get; set; }

    public decimal SecurityDeposit { get; set; }

    public decimal DiscountPercent { get; set; }

    public decimal DepositPayable { get; set; }

    public OrderStatus Status { get; set; }

    public DateTime OrderDate { get; set; }

    public virtual ConnectionType ConnectionType { get; set; } = null!;

    public virtual ICollection<Connection> Connections { get; set; } = new List<Connection>();

    public virtual Customer Customer { get; set; } = null!;

    public virtual ICollection<FeasibilityCheck> FeasibilityChecks { get; set; } = new List<FeasibilityCheck>();

    public virtual ICollection<OrderStatusHistory> OrderStatusHistories { get; set; } = new List<OrderStatusHistory>();

    public virtual Outlet? Outlet { get; set; }

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public virtual Employee? PlacedByEmployee { get; set; }

    public virtual Plan Plan { get; set; } = null!;
}
