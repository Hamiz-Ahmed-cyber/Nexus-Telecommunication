using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Nexus.Models;

namespace Nexus.Areas.Customer.ViewModels;

// ---------- shared view models ----------
public record EmptyStateVm(string Icon, string Heading, string Text,
                           string? ActionText = null, string? Controller = null, string Action = "Index");

public record OrderRow(string OrderId, string ConnectionType, string PlanName,
                       int Connections, OrderStatus Status, DateTime OrderDate,
                       decimal DepositPayable = 0m, string? InstallationAddress = null);

public class DashboardVm
{
    public string FirstName { get; set; } = "";
    public int ActiveConnections { get; set; }
    public int OpenOrders { get; set; }
    public int UnpaidInvoices { get; set; }
    public decimal UnpaidTotal { get; set; }
    public DateOnly? NextDueDate { get; set; }
    public OrderRow? LatestOpenOrder { get; set; }
    public List<OrderRow> RecentOrders { get; set; } = new();
}

public class CustomerTrackVm
{
    public string? Query { get; set; }
    public bool HasQuery => !string.IsNullOrWhiteSpace(Query);
    public bool Found { get; set; }
    public string? ErrorMessage { get; set; }

    // Tracked Order Details
    public string? OrderId { get; set; }
    public string? ServiceType { get; set; }
    public string? PlanName { get; set; }
    public string? BillingMode { get; set; }
    public decimal BaseRate { get; set; }
    public int NumberOfConnections { get; set; }
    public decimal SecurityDeposit { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DepositPayable { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public string? InstallationAddress { get; set; }
    public string? FeasibilityRemarks { get; set; }
    public DateTime? FeasibilityCheckedAt { get; set; }

    // List of active orders the customer can click to track
    public List<OrderRow> MyOrders { get; set; } = new();
}

public class CustomerCreateOrderVm
{
    [Required(ErrorMessage = "Please select a plan.")]
    [Display(Name = "Select Plan")]
    public int PlanId { get; set; }

    [Display(Name = "Connection Service")]
    public int ConnectionTypeId { get; set; }

    [Required(ErrorMessage = "Please specify number of connections.")]
    [Range(1, 50, ErrorMessage = "Connections must be between 1 and 50.")]
    [Display(Name = "Number of Connections")]
    public int NumberOfConnections { get; set; } = 1;

    [Required(ErrorMessage = "Please enter the installation address.")]
    [StringLength(200, ErrorMessage = "Address cannot exceed 200 characters.")]
    [Display(Name = "Installation Address")]
    public string InstallationAddress { get; set; } = string.Empty;

    public bool UseProfileAddress { get; set; } = true;
    public string ProfileAddress { get; set; } = string.Empty;
    public string CustomerType { get; set; } = "Individual";

    public List<SelectListItem> Plans { get; set; } = new();
    public List<SelectListItem> ConnectionTypes { get; set; } = new();

    // Summary calculation
    public decimal UnitDeposit { get; set; }
    public decimal TotalDeposit { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DepositPayable { get; set; }
}

public class ProfileVm
{
    public int CustomerId { get; set; }
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(100, ErrorMessage = "Name cannot exceed 100 characters.")]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your phone number.")]
    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [Display(Name = "Phone Number")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your address.")]
    [StringLength(200, ErrorMessage = "Address cannot exceed 200 characters.")]
    [Display(Name = "Billing & Home Address")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Select your city.")]
    [Display(Name = "City")]
    public int CityId { get; set; }

    public string CityName { get; set; } = string.Empty;

    [Display(Name = "Customer Type")]
    public string CustomerType { get; set; } = "Individual";

    [Display(Name = "Company Name")]
    public string? CompanyName { get; set; }

    public DateTime MemberSince { get; set; }
    public int ActiveConnectionsCount { get; set; }
    public int TotalOrdersCount { get; set; }

    public List<SelectListItem> Cities { get; set; } = new();
}

// ---------- display helpers (labels use customer language, not database language) ----------
public static class UiHelpers
{
    // Currency: the brief quotes deposits in dollars. Change the symbol here if your instructor wants another.
    public static string Money(this decimal v) => "$" + v.ToString("N2", CultureInfo.InvariantCulture);
    public static string ShortDate(this DateTime d) => d.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    public static string Label(this OrderStatus s) => s switch
    {
        OrderStatus.Pending          => "Received",
        OrderStatus.UnderFeasibility => "Under review",
        OrderStatus.Feasible         => "Approved",
        OrderStatus.NotFeasible      => "Not available",
        OrderStatus.Provisioning     => "Installing",
        OrderStatus.Completed        => "Connected",
        OrderStatus.Cancelled        => "Cancelled",
        _ => s.ToString()
    };

    public static string Tone(this OrderStatus s) => s switch
    {
        OrderStatus.Pending          => "warn",
        OrderStatus.UnderFeasibility => "info",
        OrderStatus.Feasible         => "brand",
        OrderStatus.NotFeasible      => "bad",
        OrderStatus.Provisioning     => "info",
        OrderStatus.Completed        => "ok",
        _                            => "neutral"
    };

    public static string Label(this InvoiceStatus s) => s switch
    {
        InvoiceStatus.Unpaid  => "Unpaid",
        InvoiceStatus.Paid    => "Paid",
        InvoiceStatus.Overdue => "Overdue",
        _ => s.ToString()
    };

    public static string Tone(this InvoiceStatus s) => s switch
    {
        InvoiceStatus.Paid    => "ok",
        InvoiceStatus.Overdue => "bad",
        _                     => "warn"
    };
}
