using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Nexus.Models;

namespace Nexus.ViewModels;

public class CatalogPlanVm
{
    public int PlanId { get; set; }
    public int ConnectionTypeId { get; set; }
    public string ConnectionTypeName { get; set; } = string.Empty;
    public string ConnectionTypeCode { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public string BillingMode { get; set; } = string.Empty;
    public decimal BaseRate { get; set; }
    public decimal? LocalCallRate { get; set; }
    public decimal? StdCallRate { get; set; }
    public decimal SecurityDeposit { get; set; }
    public string Speed { get; set; } = "High Speed";
    public string IncludedHardware { get; set; } = "Standard Terminal Equipment";
    public bool IsPopular { get; set; }
    public List<string> Highlights { get; set; } = new();
}

public class StorefrontVm
{
    public List<ConnectionType> ConnectionTypes { get; set; } = new();
    public List<CatalogPlanVm> Plans { get; set; } = new();
    public string? SelectedCategory { get; set; }
}

public class CheckoutVm
{
    [Required(ErrorMessage = "Please select a plan.")]
    [Display(Name = "Selected Plan")]
    public int PlanId { get; set; }

    [Display(Name = "Connection Type")]
    public int ConnectionTypeId { get; set; }

    // --- Customer Information ---
    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(100, ErrorMessage = "Full name cannot exceed 100 characters.")]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(120, ErrorMessage = "Email cannot exceed 120 characters.")]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your phone number.")]
    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [StringLength(20, ErrorMessage = "Phone number cannot exceed 20 characters.")]
    [Display(Name = "Phone Number")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your address.")]
    [StringLength(200, ErrorMessage = "Address cannot exceed 200 characters.")]
    [Display(Name = "Customer Address")]
    public string CustomerAddress { get; set; } = string.Empty;

    [Required(ErrorMessage = "Select your city.")]
    [Display(Name = "City")]
    public int CityId { get; set; }

    [Required]
    [Display(Name = "Customer Type")]
    public string CustomerType { get; set; } = "Individual"; // Individual or Corporate

    [Display(Name = "Company Name")]
    [StringLength(120, ErrorMessage = "Company name cannot exceed 120 characters.")]
    public string? CompanyName { get; set; }

    // --- Order / Installation Information ---
    [Required(ErrorMessage = "Specify number of connections.")]
    [Range(1, 50, ErrorMessage = "Number of connections must be between 1 and 50.")]
    [Display(Name = "Number of Connections")]
    public int NumberOfConnections { get; set; } = 1;

    [Required(ErrorMessage = "Enter the installation address.")]
    [StringLength(200, ErrorMessage = "Installation address cannot exceed 200 characters.")]
    [Display(Name = "Installation Address")]
    public string InstallationAddress { get; set; } = string.Empty;

    [Display(Name = "Same as customer address")]
    public bool SameAsCustomerAddress { get; set; } = true;

    // --- Live Pricing Summary ---
    public string SelectedPlanName { get; set; } = string.Empty;
    public string SelectedConnectionTypeName { get; set; } = string.Empty;
    public decimal PlanBaseRate { get; set; }
    public string PlanBillingMode { get; set; } = string.Empty;
    public decimal UnitSecurityDeposit { get; set; }
    public decimal TotalSecurityDeposit { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal DepositPayable { get; set; }

    public bool IsAuthenticatedCustomer { get; set; }

    // Dropdown options
    public List<SelectListItem> Cities { get; set; } = new();
    public List<SelectListItem> Plans { get; set; } = new();
    public List<SelectListItem> ConnectionTypes { get; set; } = new();
}

public class OrderConfirmationVm
{
    public string OrderId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string InstallationAddress { get; set; } = string.Empty;
    public string ConnectionTypeName { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public int NumberOfConnections { get; set; }
    public decimal DepositPayable { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public bool IsGuest { get; set; }
}

public class PublicOrderTrackVm
{
    public string? Query { get; set; }
    public bool Searched { get; set; }
    public bool Found { get; set; }
    public string? Message { get; set; }

    public string? OrderId { get; set; }
    public string? CustomerName { get; set; }
    public string? CityName { get; set; }
    public string? ConnectionTypeName { get; set; }
    public string? PlanName { get; set; }
    public string? BillingMode { get; set; }
    public int NumberOfConnections { get; set; }
    public decimal DepositPayable { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public string? InstallationAddress { get; set; }
    public string? FeasibilityRemarks { get; set; }
    public DateTime? FeasibilityCheckedAt { get; set; }
}
