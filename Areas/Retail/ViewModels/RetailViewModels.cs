using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Models;

namespace Nexus.Areas.Retail.ViewModels;

public record StaffInfo(int EmployeeId, string FullName, int? OutletId, string? OutletName);

// ---------- dashboard ----------
public class RetailOrderRow
{
    public string OrderId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string? Phone { get; set; }
    public string TypeName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public int Connections { get; set; }
    public decimal Payable { get; set; }
    public decimal Paid { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public bool Online { get; set; }
}

public class RetailDashboardVm
{
    public string? OutletName { get; set; }
    public bool NeedsOutlet { get; set; }
    public int MyOrdersToday { get; set; }
    public decimal MyDepositsToday { get; set; }
    public int PendingAtOutlet { get; set; }
    public int UnpaidDeposits { get; set; }
    public int TotalCustomers { get; set; }
    public List<RetailOrderRow> Recent { get; set; } = new();
}

// ---------- customers ----------
public class CustomerRow
{
    public int CustomerId { get; set; }
    public string FullName { get; set; } = "";
    public string CustomerType { get; set; } = "";
    public string? CompanyName { get; set; }
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string City { get; set; } = "";
    public bool HasLogin { get; set; }
    public int OrderCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CustomerListVm
{
    public List<CustomerRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Type { get; set; }
    public PagerVm Pager { get; set; } = new();
}

public class CustomerFormVm
{
    public int CustomerId { get; set; }

    [Required(ErrorMessage = "Enter the customer's full name."), StringLength(100)]
    public string FullName { get; set; } = "";

    [Required]
    public string CustomerType { get; set; } = "Individual";

    [StringLength(120)]
    public string? CompanyName { get; set; }

    [EmailAddress, StringLength(120)]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Enter a phone number."), StringLength(20)]
    [RegularExpression(@"^[0-9+\-\s()]{7,20}$", ErrorMessage = "Use 7 to 20 digits. Spaces, dash, plus and brackets are fine.")]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Enter the address."), StringLength(200)]
    public string Address { get; set; } = "";

    [Required(ErrorMessage = "Choose a city.")]
    public int? CityId { get; set; }

    public bool AllowDuplicatePhone { get; set; }
    public string? DuplicateOf { get; set; }
    public bool PlaceOrderNext { get; set; }
    public List<SelectListItem> Cities { get; set; } = new();
}

public record CustomerConnectionRow(string AccountId, string Plan, string Status, DateTime ActivatedAt);

public class CustomerDetailsVm
{
    public int CustomerId { get; set; }
    public string FullName { get; set; } = "";
    public string CustomerType { get; set; } = "";
    public string? CompanyName { get; set; }
    public string? Email { get; set; }
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public bool HasLogin { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<RetailOrderRow> Orders { get; set; } = new();
    public List<CustomerConnectionRow> Connections { get; set; } = new();
}

// ---------- orders ----------
public class RetailOrderListVm
{
    public List<RetailOrderRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Status { get; set; }
    public string Scope { get; set; } = "outlet";
    public PagerVm Pager { get; set; } = new();
}

public record TypeOption(int Id, string Name, decimal Deposit);
public record PlanOption(int Id, int TypeId, string Name, string Rate);
public record CustomerOption(int Id, string Text, bool Corporate, string Address);

public class RetailOrderCreateVm
{
    [Required(ErrorMessage = "Choose a customer.")] public int? CustomerId { get; set; }
    [Required(ErrorMessage = "Choose a plan.")] public int? PlanId { get; set; }
    [Range(1, 500, ErrorMessage = "Enter 1 to 500 connections.")] public int Connections { get; set; } = 1;
    [Required(ErrorMessage = "Enter the installation address."), StringLength(200)]
    public string InstallationAddress { get; set; } = "";
    public bool CollectNow { get; set; }
    public string PaymentMethod { get; set; } = "Cash";
    public string? OutletName { get; set; }
    public List<CustomerOption> Customers { get; set; } = new();
    public List<TypeOption> Types { get; set; } = new();
    public List<PlanOption> Plans { get; set; } = new();
}

public record PaymentRow(int PaymentId, DateTime When, decimal Amount, string Method, string By);

public class RetailOrderDetailsVm
{
    public string OrderId { get; set; } = "";
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string? CustomerPhone { get; set; }
    public string TypeName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string InstallationAddress { get; set; } = "";
    public int Connections { get; set; }
    public decimal SecurityDeposit { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DepositPayable { get; set; }
    public string? OutletName { get; set; }
    public string? OutletAddress { get; set; }
    public string? PlacedBy { get; set; }
    public decimal Paid { get; set; }
    public decimal Balance => Math.Max(0, DepositPayable - Paid);
    public bool CanCollect { get; set; }
    public bool CanCancel { get; set; }
    public List<PaymentRow> Payments { get; set; } = new();
    public List<HistoryRow> History { get; set; } = new();
}

public static class RetailUi
{
    public static string PlanRate(string mode, decimal rate)
    {
        var m = AdminUi.Money(rate);
        return mode switch
        {
            "Hourly" => m + " per hour",
            "UnlimitedMonthly" => m + " per month",
            "UnlimitedQuarterly" => m + " per quarter",
            "LandlineRental" => m + " monthly rental",
            _ => m
        };
    }
}
