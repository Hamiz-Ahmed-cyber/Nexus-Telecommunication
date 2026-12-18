using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

public class DashboardController : AdminBaseController
{
    public DashboardController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index()
    {
        var vm = new AdminDashboardVm();
        var staleCutoff = DateTime.UtcNow.AddDays(-7);

        vm.TotalCustomers = await Db.Customers.CountAsync();
        vm.ActiveOrders = await Db.Orders.CountAsync(o =>
            o.Status != OrderStatus.Completed && o.Status != OrderStatus.Cancelled);
        vm.ActiveConnections = await Db.Set<Connection>().CountAsync(c => c.Status == ConnectionStatus.Active);
        vm.PendingReview = await Db.Orders.CountAsync(o => o.Status == OrderStatus.Pending);
        vm.UnderFeasibility = await Db.Orders.CountAsync(o => o.Status == OrderStatus.UnderFeasibility);
        vm.OverdueInvoices = await Db.Set<Invoice>().CountAsync(i => i.Status == InvoiceStatus.Overdue);
        vm.StalePending = await Db.Orders.CountAsync(o =>
            o.Status == OrderStatus.Pending && o.OrderDate < staleCutoff);
        vm.SuspendedUsers = await Db.Users.CountAsync(u => u.IsActive == false);

        // ---- system health ----
        var sw = Stopwatch.StartNew();
        var dbOk = await Db.Database.CanConnectAsync();
        sw.Stop();
        vm.Health.Add(new HealthItem("Database", dbOk,
            dbOk ? $"Connected, answered in {sw.ElapsedMilliseconds} ms" : "Cannot connect"));

        var adminCount = await Db.Users.CountAsync(u => u.Role.RoleName == RoleNames.Admin && u.IsActive == true);
        vm.Health.Add(new HealthItem("Admin accounts", adminCount >= 1, $"{adminCount} active"));
        vm.Health.Add(new HealthItem("Order backlog", vm.StalePending == 0,
            vm.StalePending == 0 ? "No order waiting more than 7 days" : $"{vm.StalePending} pending for over 7 days"));
        vm.Health.Add(new HealthItem("Overdue bills", vm.OverdueInvoices == 0,
            vm.OverdueInvoices == 0 ? "None overdue" : $"{vm.OverdueInvoices} overdue"));
        vm.Health.Add(new HealthItem("Server time (UTC)", true, DateTime.UtcNow.ToString("dd MMM yyyy, HH:mm")));

        // ---- recent activity: take a few from each source, merge, keep the newest 12 ----
        var items = new List<ActivityItem>();

        var newUsers = await Db.Users.AsNoTracking()
            .OrderByDescending(u => u.CreatedAt).Take(6)
            .Select(u => new { u.UserId, u.Username, Role = u.Role.RoleName, u.CreatedAt })
            .ToListAsync();
        foreach (var u in newUsers)
            items.Add(new ActivityItem(u.CreatedAt, "bi-person-plus", "brand",
                $"New {u.Role} account: {u.Username}", "Users", "Details", u.UserId.ToString()));

        var newOrders = await Db.Orders.AsNoTracking()
            .OrderByDescending(o => o.OrderDate).Take(6)
            .Select(o => new { o.OrderId, o.OrderDate, Name = o.Customer.FullName })
            .ToListAsync();
        foreach (var o in newOrders)
            items.Add(new ActivityItem(o.OrderDate, "bi-bag-plus", "warn",
                $"Order {o.OrderId} placed by {o.Name}", "Orders", "Details", o.OrderId));

        var changes = await Db.Set<OrderStatusHistory>().AsNoTracking()
            .OrderByDescending(h => h.ChangedAt).Take(6)
            .Select(h => new { h.OrderId, h.NewStatus, h.ChangedAt })
            .ToListAsync();
        foreach (var h in changes)
            items.Add(new ActivityItem(h.ChangedAt, "bi-arrow-repeat", "info",
                $"Order {h.OrderId} moved to {h.NewStatus}", "Orders", "Details", h.OrderId));

        var audits = await Db.AuditLogs.AsNoTracking()
            .OrderByDescending(a => a.CreatedAt).Take(6).ToListAsync();
        foreach (var a in audits)
            items.Add(new ActivityItem(a.CreatedAt, "bi-shield-check", "neutral",
                $"{a.Username}: {a.Action} {a.EntityType} {a.EntityId}".Trim(), "Logs", "Index", null));

        vm.Activity = items.OrderByDescending(i => i.When).Take(12).ToList();

        ViewData["Title"] = "Dashboard";
        ViewData["Subtitle"] = "What needs your attention today.";
        return View(vm);
    }
}
