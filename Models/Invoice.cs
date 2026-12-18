using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class Invoice
{
    public int InvoiceId { get; set; }

    public string AccountId { get; set; } = null!;

    public DateOnly BillingMonth { get; set; }

    public decimal PlanCharge { get; set; }

    public decimal UsageCharge { get; set; }

    public decimal EquipmentCharge { get; set; }

    public decimal Subtotal { get; set; }

    public decimal TaxRate { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public InvoiceStatus Status { get; set; }

    public DateOnly DueDate { get; set; }

    public DateTime GeneratedAt { get; set; }

    public virtual Connection Account { get; set; } = null!;

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
