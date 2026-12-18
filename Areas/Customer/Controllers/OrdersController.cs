using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Customer.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Customer.Controllers;

public class OrdersController : CustomerBaseController
{
    private readonly OrderService _orderService;

    public OrdersController(NexusDbContext db, OrderService orderService) : base(db)
    {
        _orderService = orderService;
    }

    // GET: /Customer/Orders
    public async Task<IActionResult> Index()
    {
        var orders = await Db.Orders
            .AsNoTracking()
            .Include(o => o.ConnectionType)
            .Include(o => o.Plan)
            .Where(o => o.CustomerId == CurrentCustomer.CustomerId)
            .OrderByDescending(o => o.OrderDate)
            .Select(o => new OrderRow(
                o.OrderId,
                o.ConnectionType.Name,
                o.Plan.PlanName,
                o.NumberOfConnections,
                o.Status,
                o.OrderDate,
                o.DepositPayable,
                o.InstallationAddress
            ))
            .ToListAsync();

        return View(orders);
    }

    // GET: /Customer/Orders/Create
    public async Task<IActionResult> Create()
    {
        var plans = await Db.Plans
            .Include(p => p.ConnectionType)
            .Where(p => p.IsActive)
            .OrderBy(p => p.ConnectionTypeId)
            .ThenBy(p => p.BaseRate)
            .ToListAsync();

        var selectedPlan = plans.FirstOrDefault();
        var pricing = selectedPlan != null
            ? _orderService.CalculatePricing(selectedPlan.ConnectionType, CurrentCustomer.CustomerType, 1)
            : new PricingBreakdown(0, 0, 0, 0, 0);

        var vm = new CustomerCreateOrderVm
        {
            Plans = plans.Select(p => new SelectListItem
            {
                Value = p.PlanId.ToString(),
                Text = $"{p.PlanName} ({p.ConnectionType.Name} - ${p.BaseRate:N2}/{p.BillingMode})"
            }).ToList(),
            ProfileAddress = CurrentCustomer.Address,
            InstallationAddress = CurrentCustomer.Address,
            UseProfileAddress = true,
            CustomerType = CurrentCustomer.CustomerType,
            UnitDeposit = pricing.UnitDeposit,
            TotalDeposit = pricing.TotalDeposit,
            DiscountPercent = pricing.DiscountPercent,
            DepositPayable = pricing.DepositPayable
        };

        if (selectedPlan != null)
        {
            vm.PlanId = selectedPlan.PlanId;
            vm.ConnectionTypeId = selectedPlan.ConnectionTypeId;
        }

        return View(vm);
    }

    // POST: /Customer/Orders/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CustomerCreateOrderVm vm)
    {
        if (vm.UseProfileAddress)
        {
            vm.InstallationAddress = CurrentCustomer.Address;
            ModelState.Remove(nameof(vm.InstallationAddress));
        }

        var plan = await Db.Plans
            .Include(p => p.ConnectionType)
            .FirstOrDefaultAsync(p => p.PlanId == vm.PlanId && p.IsActive);

        if (plan == null)
        {
            ModelState.AddModelError(nameof(vm.PlanId), "The selected plan is not active or available.");
        }

        if (!ModelState.IsValid)
        {
            var plans = await Db.Plans
                .Include(p => p.ConnectionType)
                .Where(p => p.IsActive)
                .ToListAsync();

            vm.Plans = plans.Select(p => new SelectListItem
            {
                Value = p.PlanId.ToString(),
                Text = $"{p.PlanName} ({p.ConnectionType.Name} - ${p.BaseRate:N2}/{p.BillingMode})"
            }).ToList();
            vm.ProfileAddress = CurrentCustomer.Address;

            if (plan != null)
            {
                var pricing = _orderService.CalculatePricing(plan.ConnectionType, CurrentCustomer.CustomerType, vm.NumberOfConnections);
                vm.UnitDeposit = pricing.UnitDeposit;
                vm.TotalDeposit = pricing.TotalDeposit;
                vm.DiscountPercent = pricing.DiscountPercent;
                vm.DepositPayable = pricing.DepositPayable;
            }

            return View(vm);
        }

        var order = await _orderService.PlaceOrderAsync(
            CurrentCustomer.CustomerId,
            plan!.ConnectionTypeId,
            plan.PlanId,
            vm.InstallationAddress.Trim(),
            vm.NumberOfConnections,
            CurrentCustomer.CustomerType
        );

        TempData["SuccessMessage"] = $"Your order {order.OrderId} has been created successfully.";
        return RedirectToAction("Index", "Track", new { id = order.OrderId });
    }
}
