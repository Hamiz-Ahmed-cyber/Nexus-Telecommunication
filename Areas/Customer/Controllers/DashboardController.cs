using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Customer.ViewModels;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Areas.Customer.Controllers;

public class DashboardController : CustomerBaseController
{
    public DashboardController(NexusDbContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        var id = CurrentCustomer.CustomerId;

        var orders = Db.Orders.AsNoTracking().Where(o => o.CustomerId == id);
        var unpaid = Db.Invoices.AsNoTracking()
            .Where(i => i.Account.CustomerId == id && i.Status != InvoiceStatus.Paid);

        var recent = await orders
            .OrderByDescending(o => o.OrderDate)
            .Take(5)
            .Select(o => new OrderRow(o.OrderId, o.ConnectionType.Name, o.Plan.PlanName,
                                      o.NumberOfConnections, o.Status, o.OrderDate))
            .ToListAsync();

        var vm = new DashboardVm
        {
            FirstName = CurrentCustomer.FullName.Split(' ')[0],
            ActiveConnections = await Db.Connections
                .CountAsync(c => c.CustomerId == id && c.Status == ConnectionStatus.Active),
            OpenOrders = await orders.CountAsync(o =>
                o.Status != OrderStatus.Completed && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.NotFeasible),
            UnpaidInvoices = await unpaid.CountAsync(),
            UnpaidTotal = await unpaid.SumAsync(i => (decimal?)i.TotalAmount) ?? 0m,
            NextDueDate = await unpaid.MinAsync(i => (DateOnly?)i.DueDate),
            RecentOrders = recent,
            LatestOpenOrder = recent.FirstOrDefault(o =>
                o.Status != OrderStatus.Completed && o.Status != OrderStatus.Cancelled)
        };
        return View(vm);
    }
}
