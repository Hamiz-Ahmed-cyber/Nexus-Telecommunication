using System;
using System.Collections.Generic;

namespace Nexus.Models;

public partial class Payment
{
    public int PaymentId { get; set; }

    public string PaymentType { get; set; } = null!;

    public string? OrderId { get; set; }

    public int? InvoiceId { get; set; }

    public decimal Amount { get; set; }

    public string Method { get; set; } = null!;

    public int ReceivedByUserId { get; set; }

    public DateTime PaidAt { get; set; }

    public virtual Invoice? Invoice { get; set; }

    public virtual Order? Order { get; set; }

    public virtual User ReceivedByUser { get; set; } = null!;
}
