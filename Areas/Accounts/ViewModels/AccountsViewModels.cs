using System.ComponentModel.DataAnnotations;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Models;

namespace Nexus.Areas.Accounts.ViewModels;

public record AccStaff(int EmployeeId, string FullName);

// ----------------------------------------------------------------- rows used in lists

public class InvoiceRow
{
    public int InvoiceId { get; set; }
    public string AccountId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public DateOnly BillingMonth { get; set; }
    public DateOnly DueDate { get; set; }
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public InvoiceStatus Status { get; set; }
    public decimal Balance => Math.Max(0m, Total - Paid);
}

public class AccPaymentRow
{
    public int PaymentId { get; set; }
    public DateTime PaidAt { get; set; }
    public string Type { get; set; } = "";
    public string? OrderId { get; set; }
    public int? InvoiceId { get; set; }
    public string Customer { get; set; } = "";
    public decimal Amount { get; set; }
    public string Method { get; set; } = "";
    public string ReceivedBy { get; set; } = "";
}

public class DepositRow
{
    public string OrderId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string TypeName { get; set; } = "";
    public int Connections { get; set; }
    public decimal Payable { get; set; }
    public decimal Paid { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public decimal Balance => Math.Max(0m, Payable - Paid);
}

// ----------------------------------------------------------------- dashboard

public class AccDashboardVm
{
    public decimal CollectedToday { get; set; }
    public decimal CollectedMonth { get; set; }
    public decimal Outstanding { get; set; }
    public int OverdueCount { get; set; }
    public decimal OverdueAmount { get; set; }
    public int DepositsDue { get; set; }
    public decimal DepositsDueAmount { get; set; }
    public int InvoicesThisMonth { get; set; }
    public int ConnectionsNotBilled { get; set; }
    public List<AccPaymentRow> RecentPayments { get; set; } = new();
    public List<InvoiceRow> OverdueInvoices { get; set; } = new();
}

// ----------------------------------------------------------------- deposits

public class DepositListVm
{
    public List<DepositRow> Rows { get; set; } = new();
    public string View { get; set; } = "due";      // due / paid / all
    public string? Q { get; set; }
    public int DueCount { get; set; }
    public PagerVm Pager { get; set; } = new();
}

// ----------------------------------------------------------------- invoices

public class InvoiceListVm
{
    public List<InvoiceRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Status { get; set; }
    public string? Month { get; set; }            // yyyy-MM
    public decimal PageBalance { get; set; }
    public PagerVm Pager { get; set; } = new();
}

public class BillingRunRow
{
    public DateOnly Month { get; set; }
    public int Invoices { get; set; }
    public decimal Total { get; set; }
}

public class GenerateVm
{
    public string Month { get; set; } = "";       // yyyy-MM, never in the future
    public string MaxMonth { get; set; } = "";
    public int EligibleNow { get; set; }          // active connections with no invoice for that month
    public List<BillingRunRow> Runs { get; set; } = new();
}

public class InvoiceDetailsVm
{
    public int InvoiceId { get; set; }
    public string AccountId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public int CustomerId { get; set; }
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string BillingMode { get; set; } = "";
    public DateOnly BillingMonth { get; set; }
    public DateOnly DueDate { get; set; }
    public DateTime GeneratedAt { get; set; }
    public decimal PlanCharge { get; set; }
    public decimal UsageCharge { get; set; }
    public decimal EquipmentCharge { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public InvoiceStatus Status { get; set; }
    public decimal Paid { get; set; }
    public decimal Balance => Math.Max(0m, Total - Paid);
    public List<AccPaymentRow> Payments { get; set; } = new();
}

// ----------------------------------------------------------------- payments

public class PaymentListVm
{
    public List<AccPaymentRow> Rows { get; set; } = new();
    public string? Type { get; set; }
    public string? Method { get; set; }
    public string? From { get; set; }
    public string? To { get; set; }
    public string? Q { get; set; }
    public decimal PageTotal { get; set; }
    public PagerVm Pager { get; set; } = new();
}

public class ReceiptVm
{
    public int PaymentId { get; set; }
    public DateTime PaidAt { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = "";
    public string ReceivedBy { get; set; } = "";
    public string Type { get; set; } = "";
    public string Reference { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal DueTotal { get; set; }         // deposit payable, or invoice total
    public decimal PaidToDate { get; set; }
    public decimal Balance => Math.Max(0m, DueTotal - PaidToDate);
}

// ----------------------------------------------------------------- usage

public class UsageRow
{
    public string AccountId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string BillingMode { get; set; } = "";
    public bool HasRecord { get; set; }
    public decimal Hours { get; set; }
    public int LocalMinutes { get; set; }
    public int StdMinutes { get; set; }
}

public class UsageListVm
{
    public List<UsageRow> Rows { get; set; } = new();
    public string Month { get; set; } = "";
    public string? Q { get; set; }
    public PagerVm Pager { get; set; } = new();
}

public class UsageFormVm
{
    [Required] public string AccountId { get; set; } = "";
    [Required] public string Month { get; set; } = "";          // yyyy-MM

    [Range(0, 99999.99, ErrorMessage = "Hours must be between 0 and 99999.99.")]
    public decimal Hours { get; set; }

    [Range(0, 1000000, ErrorMessage = "Minutes must be a whole number of 0 or more.")]
    public int LocalMinutes { get; set; }

    [Range(0, 1000000, ErrorMessage = "Minutes must be a whole number of 0 or more.")]
    public int StdMinutes { get; set; }

    // shown, not posted
    public string CustomerName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string BillingMode { get; set; } = "";
    public bool UsesHours => BillingMode == "Hourly";
    public bool UsesMinutes => BillingMode == "LandlineRental";
}

// ----------------------------------------------------------------- reports

public class DayTotalRow
{
    public DateTime Day { get; set; }
    public int Count { get; set; }
    public decimal Deposits { get; set; }
    public decimal Bills { get; set; }
    public decimal Total => Deposits + Bills;
}

public class ReportVm
{
    public string Month { get; set; } = "";
    public List<DayTotalRow> Days { get; set; } = new();
    public Dictionary<string, decimal> ByMethod { get; set; } = new();
    public decimal Deposits { get; set; }
    public decimal Bills { get; set; }
    public decimal Invoiced { get; set; }          // total of invoices generated for the billing month
    public int InvoiceCount { get; set; }
    public decimal OutstandingNow { get; set; }
}

public class OutstandingVm
{
    public List<InvoiceRow> Rows { get; set; } = new();
    public decimal Total { get; set; }
    public DateTime PrintedAt { get; set; }
}

// ----------------------------------------------------------------- customers

public class AccCustomerRow
{
    public int CustomerId { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Type { get; set; } = "";
    public int Connections { get; set; }
    public decimal Outstanding { get; set; }
}

public class AccCustomerListVm
{
    public List<AccCustomerRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public bool OnlyOwing { get; set; }
    public PagerVm Pager { get; set; } = new();
}

public class AccCustomerDetailsVm
{
    public int CustomerId { get; set; }
    public string FullName { get; set; } = "";
    public string Type { get; set; } = "";
    public string? Company { get; set; }
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public int ActiveConnections { get; set; }
    public decimal Outstanding { get; set; }
    public List<DepositRow> Deposits { get; set; } = new();
    public List<InvoiceRow> Invoices { get; set; } = new();
    public List<AccPaymentRow> Payments { get; set; } = new();
}

// ----------------------------------------------------------------- small helpers for views

public static class AccUi
{
    public static string Month(DateOnly d) => d.ToString("MMM yyyy");
    public static string Day(DateOnly d) => d.ToString("dd MMM yyyy");
    public static string Money(decimal v) => AdminUi.Money(v);

    public static string InvLabel(InvoiceStatus s) => s switch
    {
        InvoiceStatus.Paid => "Paid",
        InvoiceStatus.Overdue => "Overdue",
        _ => "Unpaid"
    };

    public static string InvTone(InvoiceStatus s) => s switch
    {
        InvoiceStatus.Paid => "ok",
        InvoiceStatus.Overdue => "bad",
        _ => "warn"
    };

    public static string TypeLabel(string type) => type == "SecurityDeposit" ? "Deposit" : "Bill";
}
