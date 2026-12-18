using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Nexus.Areas.Admin.ViewModels;

/// <summary>Stock below this many units is flagged "low".</summary>
public static class AdmStock
{
    public const int LowLevel = 5;
}

// =================================================================== cities
public class AdmCityRow
{
    public int CityId { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public int Customers { get; set; }
    public int Outlets { get; set; }
    public int Connections { get; set; }
    public bool InUse => Customers + Outlets + Connections > 0;
}

public class AdmCityForm
{
    public int CityId { get; set; }

    [Required, StringLength(60)]
    public string Name { get; set; } = "";

    [Required, RegularExpression(@"^[0-9]{3}$", ErrorMessage = "The city code must be exactly 3 digits, for example 021.")]
    public string Code { get; set; } = "";

    /// <summary>True when connections already carry this code in their Account IDs, so it can no longer change.</summary>
    public bool CodeLocked { get; set; }
    public bool IsNew => CityId == 0;
}

// ================================================================= outlets
public class AdmOutletRow
{
    public int OutletId { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public string? Phone { get; set; }
    public int Employees { get; set; }
    public int Orders { get; set; }
}

public class AdmOutletForm
{
    public int OutletId { get; set; }

    [Required, StringLength(80)]
    public string Name { get; set; } = "";

    [Required, StringLength(200)]
    public string Address { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Choose a city.")]
    public int CityId { get; set; }

    [StringLength(20), RegularExpression(@"^[0-9+\-\s()]*$", ErrorMessage = "Use digits, spaces, + - ( ) only.")]
    public string? Phone { get; set; }

    public List<SelectListItem> Cities { get; set; } = new();
    public bool IsNew => OutletId == 0;
}

// ============================================================== employees
public class AdmEmployeeRow
{
    public int EmployeeId { get; set; }
    public int UserId { get; set; }
    public string FullName { get; set; } = "";
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public string? Designation { get; set; }
    public string? Phone { get; set; }
    public string? Outlet { get; set; }
    public bool IsActive { get; set; }
}

public class AdmEmployeeListVm
{
    public List<AdmEmployeeRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Role { get; set; }
    public int? OutletId { get; set; }
    public string? Status { get; set; }
    public List<SelectListItem> Roles { get; set; } = new();
    public List<SelectListItem> Outlets { get; set; } = new();
    public PagerVm Pager { get; set; } = new();
}

public class AdmEmployeeCreateVm
{
    [Required, StringLength(100)]
    public string FullName { get; set; } = "";

    [Required, StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9._-]+$", ErrorMessage = "Use letters, digits, dot, dash or underscore only.")]
    public string Username { get; set; } = "";

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "Use at least 8 characters.")]
    public string Password { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Choose a role.")]
    public int RoleId { get; set; }

    [StringLength(20), RegularExpression(@"^[0-9+\-\s()]*$", ErrorMessage = "Use digits, spaces, + - ( ) only.")]
    public string? Phone { get; set; }

    [StringLength(50)]
    public string? Designation { get; set; }

    public int? OutletId { get; set; }

    public List<SelectListItem> Roles { get; set; } = new();
    public List<SelectListItem> Outlets { get; set; } = new();
}

public class AdmEmployeeEditVm
{
    public int EmployeeId { get; set; }
    public int UserId { get; set; }

    // shown, not editable here (role changes live in Users > Edit)
    public string Username { get; set; } = "";
    public string RoleName { get; set; } = "";
    public bool IsRetail { get; set; }

    [Required, StringLength(100)]
    public string FullName { get; set; } = "";

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = "";

    [StringLength(20), RegularExpression(@"^[0-9+\-\s()]*$", ErrorMessage = "Use digits, spaces, + - ( ) only.")]
    public string? Phone { get; set; }

    [StringLength(50)]
    public string? Designation { get; set; }

    public int? OutletId { get; set; }
    public List<SelectListItem> Outlets { get; set; } = new();
}

public class AdmEmployeeDetailsVm
{
    public AdmEmployeeRow Row { get; set; } = new();
    public int OrdersPlaced { get; set; }
    public int ChecksDone { get; set; }
    public int PaymentsReceived { get; set; }
    public decimal AmountReceived { get; set; }
    public List<AuditRow> Activity { get; set; } = new();
}

// ================================================================= vendors
public class AdmVendorRow
{
    public int VendorId { get; set; }
    public string Name { get; set; } = "";
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public int Items { get; set; }
    public int Units { get; set; }
}

public class AdmVendorForm
{
    public int VendorId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = "";

    [StringLength(100)]
    public string? ContactPerson { get; set; }

    [StringLength(20), RegularExpression(@"^[0-9+\-\s()]*$", ErrorMessage = "Use digits, spaces, + - ( ) only.")]
    public string? Phone { get; set; }

    [EmailAddress, StringLength(120)]
    public string? Email { get; set; }

    [StringLength(200)]
    public string? Address { get; set; }

    public bool IsNew => VendorId == 0;
}

// =============================================================== equipment
public class AdmEquipmentRow
{
    public int EquipmentId { get; set; }
    public string Type { get; set; } = "";
    public string Model { get; set; } = "";
    public string Vendor { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public decimal MonthlyCharge { get; set; }
    public int Stock { get; set; }
    public int InUse { get; set; }              // connections using this model
    public bool Low => Stock < AdmStock.LowLevel;
}

public class AdmEquipmentListVm
{
    public List<AdmEquipmentRow> Rows { get; set; } = new();
    public string? Q { get; set; }
    public string? Type { get; set; }
    public int? VendorId { get; set; }
    public bool LowOnly { get; set; }
    public int TotalUnits { get; set; }
    public int LowCount { get; set; }
    public List<SelectListItem> Vendors { get; set; } = new();
    public PagerVm Pager { get; set; } = new();
}

public class AdmEquipmentForm
{
    public int EquipmentId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a vendor.")]
    public int VendorId { get; set; }

    [Required]
    public string EquipmentType { get; set; } = "Modem";     // Modem / Router

    [Required, StringLength(80)]
    public string Model { get; set; } = "";

    [Range(0.01, 99999999.99, ErrorMessage = "Enter a price above zero.")]
    public decimal UnitPrice { get; set; }

    [Range(0, 99999999.99, ErrorMessage = "Enter 0 or more.")]
    public decimal MonthlyCharge { get; set; }

    /// <summary>Only used when creating. Later changes go through Restock / Adjust so each one is logged.</summary>
    [Range(0, 100000, ErrorMessage = "Enter 0 or more.")]
    public int QuantityInStock { get; set; }

    public List<SelectListItem> Vendors { get; set; } = new();
    public bool IsNew => EquipmentId == 0;
    public int CurrentStock { get; set; }
}

// ================================================================== plans
public class AdmPlanRow
{
    public int PlanId { get; set; }
    public string TypeCode { get; set; } = "";
    public string TypeName { get; set; } = "";
    public string PlanName { get; set; } = "";
    public string BillingMode { get; set; } = "";
    public decimal BaseRate { get; set; }
    public decimal? LocalRate { get; set; }
    public decimal? StdRate { get; set; }
    public bool IsActive { get; set; }
    public int Orders { get; set; }
    public int Connections { get; set; }
    public bool InUse => Orders + Connections > 0;
}

public record AdmDepositRow(string TypeName, decimal Deposit);

public class AdmPlanListVm
{
    public List<AdmPlanRow> Rows { get; set; } = new();
    public int? TypeId { get; set; }
    public string? Status { get; set; }
    public List<SelectListItem> Types { get; set; } = new();
    public List<AdmDepositRow> Deposits { get; set; } = new();
}

public class AdmPlanForm
{
    public int PlanId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a connection type.")]
    public int ConnectionTypeId { get; set; }

    [Required, StringLength(80)]
    public string PlanName { get; set; } = "";

    [Required]
    public string BillingMode { get; set; } = "";

    [Range(0.01, 99999999.99, ErrorMessage = "Enter a rate above zero.")]
    public decimal BaseRate { get; set; }

    [Range(0, 999999.9999, ErrorMessage = "Enter 0 or more.")]
    public decimal? LocalCallRate { get; set; }

    [Range(0, 999999.9999, ErrorMessage = "Enter 0 or more.")]
    public decimal? StdCallRate { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>The plan already has orders or connections, so its type and billing mode are frozen.</summary>
    public bool Locked { get; set; }
    public string TypeName { get; set; } = "";

    public List<SelectListItem> Types { get; set; } = new();
    public List<SelectListItem> Modes { get; set; } = new();
    /// <summary>ConnectionTypeId -> D / B / T, so the page can show only the modes that fit the chosen type.</summary>
    public Dictionary<int, string> TypeCodes { get; set; } = new();
    public bool IsNew => PlanId == 0;
}
