using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class FeasibilityCheck
{
    public int CheckId { get; set; }

    public string OrderId { get; set; } = null!;

    public int TechnicianId { get; set; }

    public decimal DistanceKm { get; set; }

    public bool ServerAvailable { get; set; }

    public bool IsFeasible { get; set; }

    public string? Remarks { get; set; }

    public DateTime CheckedAt { get; set; }

    public virtual Order Order { get; set; } = null!;

    public virtual Employee Technician { get; set; } = null!;
}
