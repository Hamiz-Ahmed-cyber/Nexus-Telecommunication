using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class Customer
{
    public int CustomerId { get; set; }

    public int? UserId { get; set; }

    public string FullName { get; set; } = null!;

    public string CustomerType { get; set; } = null!;

    public string? CompanyName { get; set; }

    public string? Email { get; set; }

    public string Phone { get; set; } = null!;

    public string Address { get; set; } = null!;

    public int CityId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual City City { get; set; } = null!;

    public virtual ICollection<Connection> Connections { get; set; } = new List<Connection>();

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual User? User { get; set; }
}
