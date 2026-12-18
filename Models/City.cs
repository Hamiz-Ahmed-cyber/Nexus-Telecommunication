using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class City
{
    public int CityId { get; set; }

    public string CityName { get; set; } = null!;

    public string CityCode { get; set; } = null!;

    public virtual ICollection<Connection> Connections { get; set; } = new List<Connection>();

    public virtual ICollection<Customer> Customers { get; set; } = new List<Customer>();

    public virtual ICollection<Outlet> Outlets { get; set; } = new List<Outlet>();
}
