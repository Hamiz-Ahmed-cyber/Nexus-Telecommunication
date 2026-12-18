using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Models;

namespace Nexus.Areas.Technical.ViewModels;

public record TechStaff(int EmployeeId, string FullName);

// ---------- shared row ----------
public class TechOrderRow
{
    public string OrderId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string? Phone { get; set; }
    public string City { get; set; } = "";
    public string TypeName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public int Connections { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public DateTime? ScheduledDate { get; set; }
    public string? Technician { get; set; }
}

// ---------- dashboard ----------
public class TechDashboardVm
{
    public int AwaitingFeasibility { get; set; }
    public int ReadyToProvision { get; set; }
    public int InInstallation { get; set; }
    public int InactiveConnections { get; set; }
    public int MyChecksThisMonth { get; set; }
    public int LowStockItems { get; set; }
    public List<TechOrderRow> Today { get; set; } = new();
    public List<TechOrderRow> Oldest { get; set; } = new();
}

// ---------- work queue ----------
public class QueueVm
{
    public List<TechOrderRow> Rows { get; set; } = new();
    public string Stage { get; set; } = "feasibility";
    public string? Q { get; set; }
    public Dictionary<string, int> Counts { get; set; } = new();
    public PagerVm Pager { get; set; } = new();
}

// ---------- order details ----------
public record CheckRow(DateTime When, decimal DistanceKm, bool ServerAvailable, bool IsFeasible, string? Remarks, string Technician);

public class TechConnectionRow
{
    public string AccountId { get; set; } = "";
    public string OrderId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string City { get; set; } = "";
    public string? Equipment { get; set; }
    public ConnectionStatus Status { get; set; }
    public DateTime ActivatedAt { get; set; }
    public DateTime? DeactivatedAt { get; set; }
}

public class TechOrderDetailsVm
{
    public string OrderId { get; set; } = "";
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string? CustomerPhone { get; set; }
    public string CustomerCity { get; set; } = "";
    public string TypeName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string InstallationAddress { get; set; } = "";
    public int Connections { get; set; }
    public DateTime? ScheduledDate { get; set; }
    public string? Technician { get; set; }

    public bool CanCheck { get; set; }
    public bool CanProvision { get; set; }
    public bool CanSchedule { get; set; }
    public List<SelectListItem> ManualMoves { get; set; } = new();
    public List<SelectListItem> Technicians { get; set; } = new();

    public List<CheckRow> Checks { get; set; } = new();
    public List<TechConnectionRow> Accounts { get; set; } = new();
    public List<HistoryRow> History { get; set; } = new();
}

// ---------- feasibility ----------
public class FeasibilityFormVm
{
    public string OrderId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string InstallationAddress { get; set; } = "";
    public string TypeName { get; set; } = "";
    public string CustomerCity { get; set; } = "";

    [Range(0, 999.99, ErrorMessage = "Enter the distance in km, from 0 to 999.99.")]
    public decimal DistanceKm { get; set; }

    public bool ServerAvailable { get; set; } = true;

    [Required(ErrorMessage = "Choose a verdict.")]
    public string? Verdict { get; set; }          // "feasible" or "notfeasible"

    [StringLength(250)]
    public string? Remarks { get; set; }
}

public class CheckListRow
{
    public DateTime CheckedAt { get; set; }
    public string OrderId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public decimal DistanceKm { get; set; }
    public bool ServerAvailable { get; set; }
    public bool IsFeasible { get; set; }
    public string Technician { get; set; } = "";
    public string? Remarks { get; set; }
}

public class CheckListVm
{
    public List<CheckListRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Verdict { get; set; }
    public PagerVm Pager { get; set; } = new();
}

// ---------- provisioning ----------
public record EquipmentOption(int Id, string Text, int Stock);

public class ProvisionFormVm
{
    public string OrderId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string InstallationAddress { get; set; } = "";
    public string TypeName { get; set; } = "";
    public string TypeLetter { get; set; } = "";
    public int Connections { get; set; }

    [Required(ErrorMessage = "Choose the city for the Account IDs.")]
    public int? CityId { get; set; }

    public int? EquipmentId { get; set; }

    public List<SelectListItem> Cities { get; set; } = new();
    public List<EquipmentOption> Equipment { get; set; } = new();
    public bool UsesEquipment => TypeLetter == "D" || TypeLetter == "B";
}

// ---------- connections ----------
public class ConnectionListVm
{
    public List<TechConnectionRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Status { get; set; }
    public PagerVm Pager { get; set; } = new();
}

public class ConnectionDetailsVm
{
    public TechConnectionRow Connection { get; set; } = new();
    public string? Phone { get; set; }
    public string InstallationAddress { get; set; } = "";
    public OrderStatus OrderStatus { get; set; }
}

// ---------- stock ----------
public class StockRow
{
    public int EquipmentId { get; set; }
    public string Type { get; set; } = "";
    public string Model { get; set; } = "";
    public string Vendor { get; set; } = "";
    public int Stock { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal MonthlyCharge { get; set; }
    public bool Low => Stock < TechUi.LowStockLevel;
}

public static class TechUi
{
    public const int LowStockLevel = 5;

    public static string ConnTone(ConnectionStatus s) => s == ConnectionStatus.Active ? "ok" : "warn";
    public static string ConnLabel(ConnectionStatus s) => s == ConnectionStatus.Active ? "Active" : "Inactive";
}
