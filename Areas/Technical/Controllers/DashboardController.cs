using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Technical.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Technical.Controllers;

public class DashboardController : TechnicalBaseController
{
    public DashboardController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index()
    {
        var localNow = LocalNow();
        var day = localNow.Date;
        var nextDay = day.AddDays(1);
        var monthStartUtc = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var me = Staff.EmployeeId;

        var vm = new TechDashboardVm();

        vm.AwaitingFeasibility = await Db.Orders.CountAsync(o =>
            o.Status == OrderStatus.Pending || o.Status == OrderStatus.UnderFeasibility);
        vm.ReadyToProvision = await Db.Orders.CountAsync(o => o.Status == OrderStatus.Feasible);
        vm.InInstallation = await Db.Orders.CountAsync(o => o.Status == OrderStatus.Provisioning);
        vm.InactiveConnections = await Db.Set<Connection>().CountAsync(c => c.Status == ConnectionStatus.Inactive);
        vm.MyChecksThisMonth = await Db.Set<FeasibilityCheck>()
            .CountAsync(f => f.TechnicianId == me && f.CheckedAt >= monthStartUtc);
        vm.LowStockItems = await Db.Set<Equipment>().CountAsync(e => e.QuantityInStock < TechUi.LowStockLevel);

        // Visits booked for today (local date), still not finished.
        vm.Today = await ToRows(Db.Orders.AsNoTracking().Where(o =>
                o.ScheduledDate != null && o.ScheduledDate >= day && o.ScheduledDate < nextDay
                && (o.Status == OrderStatus.Feasible || o.Status == OrderStatus.Provisioning)))
            .OrderBy(r => r.ScheduledDate).ToListAsync();

        // The oldest orders still waiting for the first technical step.
        vm.Oldest = await ToRows(Db.Orders.AsNoTracking().Where(o =>
                o.Status == OrderStatus.Pending || o.Status == OrderStatus.UnderFeasibility))
            .OrderBy(r => r.OrderDate).Take(8).ToListAsync();

        ViewData["Title"] = "Field dashboard";
        ViewData["Subtitle"] = "What is waiting for a technician.";
        return View(vm);
    }
}
