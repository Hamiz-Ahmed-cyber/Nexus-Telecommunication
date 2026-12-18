using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Retail.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Retail.Controllers;

public class DashboardController : RetailBaseController
{
    public DashboardController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index()
    {
        var today = TodayStartUtc();
        var me = Staff.EmployeeId;
        var outletId = Staff.OutletId;

        var vm = new RetailDashboardVm
        {
            OutletName = Staff.OutletName,
            NeedsOutlet = Staff.OutletId is null
        };

        vm.MyOrdersToday = await Db.Orders.CountAsync(o => o.PlacedByEmployeeId == me && o.OrderDate >= today);
        vm.MyDepositsToday = await Db.Set<Payment>()
            .Where(p => p.ReceivedByUserId == CurrentUserId && p.PaidAt >= today && p.PaymentType == "SecurityDeposit")
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;
        vm.TotalCustomers = await Db.Customers.CountAsync();

        if (outletId is not null)
        {
            vm.PendingAtOutlet = await Db.Orders.CountAsync(o =>
                o.OutletId == outletId && o.Status == OrderStatus.Pending);

            vm.UnpaidDeposits = await Db.Orders.CountAsync(o =>
                o.OutletId == outletId && o.Status != OrderStatus.Cancelled && o.DepositPayable > 0
                && !Db.Set<Payment>().Any(p => p.OrderId == o.OrderId && p.PaymentType == "SecurityDeposit"));

            vm.Recent = await ToRows(Db.Orders.AsNoTracking().Where(o => o.OutletId == outletId))
                .OrderByDescending(r => r.OrderDate).Take(8).ToListAsync();
        }

        ViewData["Title"] = "Counter dashboard";
        ViewData["Subtitle"] = "Today at your outlet.";
        return View(vm);
    }
}
