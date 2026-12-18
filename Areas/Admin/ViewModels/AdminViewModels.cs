using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;
using Nexus.Models;

namespace Nexus.Areas.Admin.ViewModels;

public class PagerVm
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 15;
    public int Total { get; set; }
    public string Controller { get; set; } = "";
    public string Action { get; set; } = "Index";
    public Dictionary<string, string?> Query { get; set; } = new();

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));

    public RouteValueDictionary RouteFor(int page)
    {
        var d = new RouteValueDictionary();
        foreach (var kv in Query)
            if (!string.IsNullOrEmpty(kv.Value)) d[kv.Key] = kv.Value;
        d["page"] = page;
        return d;
    }
}

public record HealthItem(string Label, bool Ok, string Detail);

public record ActivityItem(DateTime When, string Icon, string Tone, string Text, string? Controller, string? Action, string? Id);

public class AdminDashboardVm
{
    public int TotalCustomers { get; set; }
    public int ActiveOrders { get; set; }
    public int ActiveConnections { get; set; }
    public int PendingReview { get; set; }
    public int UnderFeasibility { get; set; }
    public int OverdueInvoices { get; set; }
    public int StalePending { get; set; }
    public int SuspendedUsers { get; set; }
    public List<HealthItem> Health { get; set; } = new();
    public List<ActivityItem> Activity { get; set; } = new();
}

// ---------- users ----------
public class UserRow
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class UserListVm
{
    public List<UserRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Role { get; set; }
    public string? Status { get; set; }
    public string Sort { get; set; } = "created";
    public bool Desc { get; set; } = true;
    public List<SelectListItem> Roles { get; set; } = new();
    public PagerVm Pager { get; set; } = new();
}

public class UserDetailsVm
{
    public UserRow User { get; set; } = new();
    public bool IsSelf { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? CustomerCity { get; set; }
    public string? EmployeeName { get; set; }
    public string? EmployeeDesignation { get; set; }
    public List<AdminOrderRow> Orders { get; set; } = new();
    public List<AuditRow> Activity { get; set; } = new();
}

public class UserEditVm
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = "";
    public int RoleId { get; set; }
    public bool IsActive { get; set; }
    public bool RoleLocked { get; set; }
    public string RoleName { get; set; } = "";
    public List<SelectListItem> Roles { get; set; } = new();
}

public class UserCreateVm
{
    [Required, StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9._-]+$", ErrorMessage = "Use letters, digits, dot, dash or underscore only.")]
    public string Username { get; set; } = "";
    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "Use at least 8 characters.")]
    public string Password { get; set; } = "";
    public int RoleId { get; set; }
    public List<SelectListItem> Roles { get; set; } = new();
}

// ---------- orders ----------
public class AdminOrderRow
{
    public string OrderId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string? Phone { get; set; }
    public string TypeName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public int Connections { get; set; }
    public decimal Payable { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
}

public class OrderListVm
{
    public List<AdminOrderRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Status { get; set; }
    public int? TypeId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string Sort { get; set; } = "date";
    public bool Desc { get; set; } = true;
    public List<SelectListItem> Types { get; set; } = new();
    public PagerVm Pager { get; set; } = new();
}

public record HistoryRow(DateTime When, string? Old, string New, string By, string? Remarks);
public record OrderConnectionRow(string AccountId, string Status);
public record FeasibilityRow(DateTime When, decimal DistanceKm, bool ServerAvailable, bool IsFeasible, string? Remarks);

public class OrderDetailsVm
{
    public string OrderId { get; set; } = "";
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string? CustomerPhone { get; set; }
    public string? CustomerType { get; set; }
    public int? CustomerUserId { get; set; }
    public string TypeName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string InstallationAddress { get; set; } = "";
    public int Connections { get; set; }
    public decimal SecurityDeposit { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DepositPayable { get; set; }
    public bool CanDelete { get; set; }
    public List<HistoryRow> History { get; set; } = new();
    public List<OrderConnectionRow> Accounts { get; set; } = new();
    public List<FeasibilityRow> Feasibility { get; set; } = new();
    public List<SelectListItem> StatusChoices { get; set; } = new();
}

public class OrderCreateVm
{
    [Required(ErrorMessage = "Choose a customer.")] public int? CustomerId { get; set; }
    [Required(ErrorMessage = "Choose a plan.")] public int? PlanId { get; set; }
    [Range(1, 500)] public int Connections { get; set; } = 1;
    [Required, StringLength(200)] public string InstallationAddress { get; set; } = "";
    [StringLength(200)] public string? Remarks { get; set; }
    public List<SelectListItem> Customers { get; set; } = new();
    public List<SelectListItem> Plans { get; set; } = new();
}

// ---------- audit ----------
public class AuditRow
{
    public DateTime CreatedAt { get; set; }
    public string Username { get; set; } = "";
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
}

public class LogListVm
{
    public List<AuditRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? EntityType { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public List<SelectListItem> EntityTypes { get; set; } = new();
    public PagerVm Pager { get; set; } = new();
}

public static class AdminUi
{
    public static string When(DateTime d) => d.ToString("dd MMM yyyy, HH:mm");
    public static string Day(DateTime d) => d.ToString("dd MMM yyyy");
    public static string Money(decimal v) => "$" + v.ToString("N2", System.Globalization.CultureInfo.InvariantCulture);

    public static string Label(OrderStatus s) => s switch
    {
        OrderStatus.Pending => "Pending",
        OrderStatus.UnderFeasibility => "Under feasibility check",
        OrderStatus.Feasible => "Feasible",
        OrderStatus.NotFeasible => "Not feasible",
        OrderStatus.Provisioning => "Provisioning",
        OrderStatus.Completed => "Completed",
        OrderStatus.Cancelled => "Cancelled",
        _ => s.ToString()
    };

    public static string Tone(OrderStatus s) => s switch
    {
        OrderStatus.Completed => "ok",
        OrderStatus.Feasible => "ok",
        OrderStatus.Pending => "warn",
        OrderStatus.UnderFeasibility => "info",
        OrderStatus.Provisioning => "info",
        OrderStatus.NotFeasible => "bad",
        OrderStatus.Cancelled => "bad",
        _ => "neutral"
    };

    public static string Initials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "A";
        return name.Trim()[0].ToString().ToUpperInvariant();
    }
}
