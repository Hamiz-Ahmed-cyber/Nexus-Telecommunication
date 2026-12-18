using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;
using Nexus.ViewModels;

namespace Nexus.Controllers;

[AllowAnonymous]
public class OrderController : Controller
{
    private readonly NexusDbContext _db;
    private readonly OrderService _orderService;

    public OrderController(NexusDbContext db, OrderService orderService)
    {
        _db = db;
        _orderService = orderService;
    }

    [HttpGet]
    public async Task<IActionResult> Checkout(int? planId)
    {
        var vm = new CheckoutVm();

        // 1. Populate Cities
        vm.Cities = await GetCitiesListAsync();

        // 2. Populate Plans and Connection Types
        var plans = await _db.Plans
            .Include(p => p.ConnectionType)
            .Where(p => p.IsActive)
            .OrderBy(p => p.ConnectionTypeId).ThenBy(p => p.BaseRate)
            .ToListAsync();

        vm.Plans = plans.Select(p => new SelectListItem
        {
            Value = p.PlanId.ToString(),
            Text = $"{p.PlanName} ({p.ConnectionType.Name} - ${p.BaseRate:N2}/{GetBillingUnit(p.BillingMode)})"
        }).ToList();

        // 3. Select default or requested plan
        var selectedPlan = plans.FirstOrDefault(p => p.PlanId == planId) ?? plans.FirstOrDefault();
        if (selectedPlan != null)
        {
            vm.PlanId = selectedPlan.PlanId;
            vm.ConnectionTypeId = selectedPlan.ConnectionTypeId;
            vm.SelectedPlanName = selectedPlan.PlanName;
            vm.SelectedConnectionTypeName = selectedPlan.ConnectionType.Name;
            vm.PlanBaseRate = selectedPlan.BaseRate;
            vm.PlanBillingMode = selectedPlan.BillingMode;

            var pricing = _orderService.CalculatePricing(selectedPlan.ConnectionType, vm.CustomerType, vm.NumberOfConnections);
            vm.UnitSecurityDeposit = pricing.UnitDeposit;
            vm.TotalSecurityDeposit = pricing.TotalDeposit;
            vm.DiscountPercent = pricing.DiscountPercent;
            vm.DiscountAmount = pricing.DiscountAmount;
            vm.DepositPayable = pricing.DepositPayable;
        }

        // 4. If customer is logged in, prefill their details
        if (User.Identity?.IsAuthenticated == true && User.IsInRole(RoleNames.Customer))
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(userIdStr, out var userId))
            {
                var customer = await _db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == userId);
                if (customer != null)
                {
                    vm.IsAuthenticatedCustomer = true;
                    vm.FullName = customer.FullName;
                    vm.Email = customer.Email ?? string.Empty;
                    vm.Phone = customer.Phone;
                    vm.CustomerAddress = customer.Address;
                    vm.InstallationAddress = customer.Address;
                    vm.CityId = customer.CityId;
                    vm.CustomerType = customer.CustomerType;
                    vm.CompanyName = customer.CompanyName;

                    // Re-calculate pricing if customer is Corporate
                    if (selectedPlan != null)
                    {
                        var pricing = _orderService.CalculatePricing(selectedPlan.ConnectionType, vm.CustomerType, vm.NumberOfConnections);
                        vm.DiscountPercent = pricing.DiscountPercent;
                        vm.DiscountAmount = pricing.DiscountAmount;
                        vm.DepositPayable = pricing.DepositPayable;
                    }
                }
            }
        }

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutVm vm)
    {
        // Re-populate dropdowns in case of validation error
        vm.Cities = await GetCitiesListAsync();
        var allPlans = await _db.Plans
            .Include(p => p.ConnectionType)
            .Where(p => p.IsActive)
            .ToListAsync();

        vm.Plans = allPlans.Select(p => new SelectListItem
        {
            Value = p.PlanId.ToString(),
            Text = $"{p.PlanName} ({p.ConnectionType.Name} - ${p.BaseRate:N2}/{GetBillingUnit(p.BillingMode)})"
        }).ToList();

        if (string.Equals(vm.CustomerType, "Corporate", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(vm.CompanyName))
        {
            ModelState.AddModelError(nameof(vm.CompanyName), "Company Name is required for corporate accounts.");
        }

        if (vm.SameAsCustomerAddress)
        {
            vm.InstallationAddress = vm.CustomerAddress;
            ModelState.Remove(nameof(vm.InstallationAddress));
        }

        var plan = allPlans.FirstOrDefault(p => p.PlanId == vm.PlanId);
        if (plan == null)
        {
            ModelState.AddModelError(nameof(vm.PlanId), "The selected plan is not available.");
        }

        if (!ModelState.IsValid)
        {
            if (plan != null)
            {
                vm.SelectedPlanName = plan.PlanName;
                vm.SelectedConnectionTypeName = plan.ConnectionType.Name;
                vm.PlanBaseRate = plan.BaseRate;
                vm.PlanBillingMode = plan.BillingMode;
                var pricing = _orderService.CalculatePricing(plan.ConnectionType, vm.CustomerType, vm.NumberOfConnections);
                vm.UnitSecurityDeposit = pricing.UnitDeposit;
                vm.TotalSecurityDeposit = pricing.TotalDeposit;
                vm.DiscountPercent = pricing.DiscountPercent;
                vm.DiscountAmount = pricing.DiscountAmount;
                vm.DepositPayable = pricing.DepositPayable;
            }
            return View(vm);
        }

        // 1. Resolve Customer (Authenticated or Guest)
        Customer customer;
        if (User.Identity?.IsAuthenticated == true && User.IsInRole(RoleNames.Customer))
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            int.TryParse(userIdStr, out var userId);
            customer = await _db.Customers.FirstOrDefaultAsync(c => c.UserId == userId)
                ?? throw new InvalidOperationException("Customer profile not found for signed-in user.");
        }
        else
        {
            // Guest Checkout
            var email = vm.Email.Trim();
            var phone = vm.Phone.Trim();

            // Find existing guest customer or create new
            var existingGuest = await _db.Customers
                .FirstOrDefaultAsync(c => c.UserId == null && (c.Email == email || c.Phone == phone));

            if (existingGuest != null)
            {
                customer = existingGuest;
                // Update latest address/city
                customer.Address = vm.CustomerAddress.Trim();
                customer.CityId = vm.CityId;
                customer.CustomerType = vm.CustomerType;
                if (!string.IsNullOrWhiteSpace(vm.CompanyName)) customer.CompanyName = vm.CompanyName.Trim();
            }
            else
            {
                customer = new Customer
                {
                    UserId = null, // Guest
                    FullName = vm.FullName.Trim(),
                    Email = email,
                    Phone = phone,
                    Address = vm.CustomerAddress.Trim(),
                    CityId = vm.CityId,
                    CustomerType = vm.CustomerType,
                    CompanyName = string.Equals(vm.CustomerType, "Corporate", StringComparison.OrdinalIgnoreCase) ? vm.CompanyName?.Trim() : null,
                    CreatedAt = DateTime.UtcNow
                };
                _db.Customers.Add(customer);
            }

            await _db.SaveChangesAsync();
        }

        // 2. Place Order using OrderService
        var order = await _orderService.PlaceOrderAsync(
            customer.CustomerId,
            plan!.ConnectionTypeId,
            plan.PlanId,
            vm.InstallationAddress.Trim(),
            vm.NumberOfConnections,
            customer.CustomerType
        );

        return RedirectToAction(nameof(Confirmation), new { id = order.OrderId });
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return RedirectToAction("Index", "Home");

        var order = await _db.Orders
            .Include(o => o.Customer)
            .Include(o => o.ConnectionType)
            .Include(o => o.Plan)
            .FirstOrDefaultAsync(o => o.OrderId == id.Trim().ToUpperInvariant());

        if (order == null) return NotFound();

        var vm = new OrderConfirmationVm
        {
            OrderId = order.OrderId,
            CustomerName = order.Customer.FullName,
            Email = order.Customer.Email ?? "N/A",
            Phone = order.Customer.Phone,
            InstallationAddress = order.InstallationAddress,
            ConnectionTypeName = order.ConnectionType.Name,
            PlanName = order.Plan.PlanName,
            NumberOfConnections = order.NumberOfConnections,
            DepositPayable = order.DepositPayable,
            Status = order.Status,
            OrderDate = order.OrderDate,
            IsGuest = order.Customer.UserId == null
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Track(string? id)
    {
        var vm = new PublicOrderTrackVm
        {
            Query = id?.Trim().ToUpperInvariant()
        };

        if (string.IsNullOrWhiteSpace(id))
        {
            return View(vm);
        }

        vm.Searched = true;

        var order = await _db.Orders
            .Include(o => o.Customer).ThenInclude(c => c.City)
            .Include(o => o.ConnectionType)
            .Include(o => o.Plan)
            .Include(o => o.FeasibilityChecks)
            .FirstOrDefaultAsync(o => o.OrderId == vm.Query);

        if (order != null)
        {
            vm.Found = true;
            vm.OrderId = order.OrderId;
            vm.CustomerName = MaskName(order.Customer.FullName);
            vm.CityName = order.Customer.City?.CityName;
            vm.ConnectionTypeName = order.ConnectionType.Name;
            vm.PlanName = order.Plan.PlanName;
            vm.BillingMode = order.Plan.BillingMode;
            vm.NumberOfConnections = order.NumberOfConnections;
            vm.DepositPayable = order.DepositPayable;
            vm.Status = order.Status;
            vm.OrderDate = order.OrderDate;
            vm.InstallationAddress = order.InstallationAddress;

            var latestFeasibility = order.FeasibilityChecks.OrderByDescending(f => f.CheckedAt).FirstOrDefault();
            if (latestFeasibility != null)
            {
                vm.FeasibilityRemarks = latestFeasibility.Remarks;
                vm.FeasibilityCheckedAt = latestFeasibility.CheckedAt;
            }
        }
        else
        {
            vm.Found = false;
            vm.Message = $"No active or past order was found with Order ID '{vm.Query}'. Please check your 11-character Order ID (e.g. B0000000001) and try again.";
        }

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> CalculatePriceJson(int planId, string? customerType, int count)
    {
        var plan = await _db.Plans.Include(p => p.ConnectionType).FirstOrDefaultAsync(p => p.PlanId == planId);
        if (plan == null) return Json(new { success = false, message = "Plan not found." });

        var pricing = _orderService.CalculatePricing(plan.ConnectionType, customerType, count);
        return Json(new
        {
            success = true,
            planName = plan.PlanName,
            connectionType = plan.ConnectionType.Name,
            baseRate = plan.BaseRate,
            unitDeposit = pricing.UnitDeposit,
            totalDeposit = pricing.TotalDeposit,
            discountPercent = pricing.DiscountPercent,
            discountAmount = pricing.DiscountAmount,
            depositPayable = pricing.DepositPayable
        });
    }

    private async Task<List<SelectListItem>> GetCitiesListAsync()
    {
        return await _db.Cities
            .OrderBy(c => c.CityName)
            .Select(c => new SelectListItem
            {
                Value = c.CityId.ToString(),
                Text = $"{c.CityName} ({c.CityCode.Trim()})"
            })
            .ToListAsync();
    }

    private static string GetBillingUnit(string billingMode) => billingMode switch
    {
        "Hourly" => "hr",
        "LandlineRental" => "mo",
        _ => "mo"
    };

    private static string MaskName(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= 1) return name;
        return $"{parts[0]} {parts[^1][0]}***";
    }
}
