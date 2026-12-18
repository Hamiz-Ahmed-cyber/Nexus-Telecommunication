using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class Equipment
{
    public int EquipmentId { get; set; }

    public int VendorId { get; set; }

    public string EquipmentType { get; set; } = null!;

    public string Model { get; set; } = null!;

    public decimal UnitPrice { get; set; }

    public decimal MonthlyCharge { get; set; }

    public int QuantityInStock { get; set; }

    public virtual ICollection<Connection> Connections { get; set; } = new List<Connection>();

    public virtual Vendor Vendor { get; set; } = null!;
}
