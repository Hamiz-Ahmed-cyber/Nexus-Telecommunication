using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class Employee
{
    public int EmployeeId { get; set; }

    public int UserId { get; set; }

    public string FullName { get; set; } = null!;

    public string? Phone { get; set; }

    public string? Designation { get; set; }

    public int? OutletId { get; set; }

    public virtual ICollection<FeasibilityCheck> FeasibilityChecks { get; set; } = new List<FeasibilityCheck>();

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual Outlet? Outlet { get; set; }

    public virtual User User { get; set; } = null!;
}
