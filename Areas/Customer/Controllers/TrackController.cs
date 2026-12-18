using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Customer.ViewModels;
using Nexus.Data;

namespace Nexus.Areas.Customer.Controllers;

public class TrackController : CustomerBaseController
{
    public TrackController(NexusDbContext db) : base(db) { }

    // GET: /Customer/Track?id=B0000000001
    public async Task<IActionResult> Index(string? id)
    {
        var vm = new CustomerTrackVm
        {
            Query = id?.Trim().ToUpperInvariant()
        };

        // Load all active or recent orders for this customer to render quick-track buttons
        vm.MyOrders = await Db.Orders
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

        // If no ID specified, default to latest open order if one exists
        if (string.IsNullOrWhiteSpace(vm.Query))
        {
            var defaultOrder = vm.MyOrders.FirstOrDefault(o => o.Status != Models.OrderStatus.Completed && o.Status != Models.OrderStatus.Cancelled)
                               ?? vm.MyOrders.FirstOrDefault();
            if (defaultOrder != null)
            {
                vm.Query = defaultOrder.OrderId;
            }
        }

        if (!string.IsNullOrWhiteSpace(vm.Query))
        {
            // Lookup order
            var order = await Db.Orders
                .Include(o => o.ConnectionType)
                .Include(o => o.Plan)
                .Include(o => o.FeasibilityChecks)
                .FirstOrDefaultAsync(o => o.OrderId == vm.Query && o.CustomerId == CurrentCustomer.CustomerId);

            if (order != null)
            {
                vm.Found = true;
                vm.OrderId = order.OrderId;
                vm.ServiceType = order.ConnectionType.Name;
                vm.PlanName = order.Plan.PlanName;
                vm.BillingMode = order.Plan.BillingMode;
                vm.BaseRate = order.Plan.BaseRate;
                vm.NumberOfConnections = order.NumberOfConnections;
                vm.SecurityDeposit = order.SecurityDeposit;
                vm.DiscountPercent = order.DiscountPercent;
                vm.DepositPayable = order.DepositPayable;
                vm.Status = order.Status;
                vm.OrderDate = order.OrderDate;
                vm.InstallationAddress = order.InstallationAddress;

                var feasibility = order.FeasibilityChecks.OrderByDescending(f => f.CheckedAt).FirstOrDefault();
                if (feasibility != null)
                {
                    vm.FeasibilityRemarks = feasibility.Remarks;
                    vm.FeasibilityCheckedAt = feasibility.CheckedAt;
                }
            }
            else
            {
                vm.Found = false;
                vm.ErrorMessage = $"No order matching '{vm.Query}' was found under your customer account.";
            }
        }

        return View(vm);
    }
}
