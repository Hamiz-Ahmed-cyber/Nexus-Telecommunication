using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Areas.Technical.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Technical.Controllers;

/// <summary>The work queue, the order page (the hub for all technical actions), scheduling and status moves.</summary>
public class OrdersController : TechnicalBaseController
{
    private const int PageSize = 15;

    // Which statuses belong to which tab of the queue.
    private static readonly Dictionary<string, OrderStatus[]> Stages = new()
    {
        ["feasibility"] = new[] { OrderStatus.Pending, OrderStatus.UnderFeasibility },
        ["provision"] = new[] { OrderStatus.Feasible },
        ["install"] = new[] { OrderStatus.Provisioning },
        ["rejected"] = new[] { OrderStatus.NotFeasible }
    };

    public OrdersController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // --------------------------------------------------------------- queue
    public async Task<IActionResult> Index(string stage = "feasibility", string? q = null, int page = 1)
    {
        if (!Stages.ContainsKey(stage)) stage = "feasibility";
        var statuses = Stages[stage];

        var query = Db.Orders.AsNoTracking().Where(o => statuses.Contains(o.Status));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(o => o.OrderId.Contains(term)
                || o.Customer.FullName.Contains(term) || o.Customer.Phone.Contains(term));
        }

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await ToRows(query).OrderBy(r => r.OrderDate)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        var counts = new Dictionary<string, int>();
        foreach (var (key, list) in Stages)
            counts[key] = await Db.Orders.CountAsync(o => list.Contains(o.Status));

        var vm = new QueueVm
        {
            Rows = rows, Stage = stage, Q = q, Counts = counts,
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Orders",
                Query = new Dictionary<string, string?> { ["stage"] = stage, ["q"] = q }
            }
        };
        ViewData["Title"] = "Work queue";
        ViewData["Subtitle"] = "Oldest orders first.";
        return View(vm);
    }

    // ------------------------------------------------------------- details
    public async Task<IActionResult> Details(string id)
    {
        var vm = await BuildDetailsAsync(id);
        if (vm is null) return NotFound();
        ViewData["Title"] = "Order " + id;
        ViewData["Subtitle"] = "Feasibility, installation and connections.";
        return View(vm);
    }

    // ------------------------------------------------------------ schedule
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Schedule(string id, DateTime? when, int? technicianId)
    {
        var order = await Db.Orders.FirstOrDefaultAsync(o => o.OrderId == id);
        if (order is null) return NotFound();

        if (!TechnicalFlow.CanSchedule(order.Status))
            return Back(id, error: "Installation can only be booked once the order is feasible.");
        if (when is null || technicianId is null)
            return Back(id, error: "Choose a date, time and technician.");
        if (when.Value < LocalNow().AddMinutes(-5))
            return Back(id, error: "The visit cannot be booked in the past.");

        var tech = await Db.Set<Employee>().Where(e => e.EmployeeId == technicianId.Value)
            .Select(e => e.FullName).FirstOrDefaultAsync();
        if (tech is null) return Back(id, error: "That technician was not found.");

        order.ScheduledDate = when.Value;
        order.TechnicianId = technicianId.Value;

        var text = $"Installation booked for {when.Value:dd MMM yyyy, HH:mm}, technician {tech}";
        AddHistory(id, order.Status, order.Status, text);
        Audit.Record("Order.Scheduled", "Order", id, text);
        await Db.SaveChangesAsync();

        return Back(id, ok: "Installation visit booked.");
    }

    // ------------------------------------------------------- manual status
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(string id, OrderStatus newStatus, string? remarks)
    {
        var order = await Db.Orders.FirstOrDefaultAsync(o => o.OrderId == id);
        if (order is null) return NotFound();

        if (!TechnicalFlow.ManualMoves(order.Status).Contains(newStatus))
            return Back(id, error: "That status change is not allowed from here.");
        if (string.IsNullOrWhiteSpace(remarks))
            return Back(id, error: "Write a short remark for the status change.");

        var old = order.Status;
        order.Status = newStatus;
        AddHistory(id, old, newStatus, remarks.Trim());
        Audit.Record("Order.StatusChanged", "Order", id, $"{old} -> {newStatus}");
        await Db.SaveChangesAsync();

        return Back(id, ok: $"Order moved to {AdminUi.Label(newStatus)}.");
    }

    // ------------------------------------------------------------- helpers
    private IActionResult Back(string id, string? ok = null, string? error = null)
    {
        if (ok is not null) TempData["Flash"] = ok;
        if (error is not null) TempData["FlashError"] = error;
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<TechOrderDetailsVm?> BuildDetailsAsync(string id)
    {
        var vm = await Db.Orders.AsNoTracking().Where(o => o.OrderId == id)
            .Select(o => new TechOrderDetailsVm
            {
                OrderId = o.OrderId, Status = o.Status, OrderDate = o.OrderDate,
                CustomerId = o.CustomerId, CustomerName = o.Customer.FullName,
                CustomerPhone = o.Customer.Phone, CustomerCity = o.Customer.City.CityName,
                TypeName = o.ConnectionType.Name, PlanName = o.Plan.PlanName,
                InstallationAddress = o.InstallationAddress, Connections = o.NumberOfConnections,
                ScheduledDate = o.ScheduledDate,
                Technician = Db.Set<Employee>().Where(e => e.EmployeeId == o.TechnicianId)
                    .Select(e => e.FullName).FirstOrDefault()
            }).FirstOrDefaultAsync();
        if (vm is null) return null;

        vm.CanCheck = TechnicalFlow.CanCheckFeasibility(vm.Status);
        vm.CanProvision = TechnicalFlow.CanProvision(vm.Status)
            && !await Db.Set<Connection>().AnyAsync(c => c.OrderId == id);
        vm.CanSchedule = TechnicalFlow.CanSchedule(vm.Status);
        vm.ManualMoves = TechnicalFlow.ManualMoves(vm.Status)
            .Select(s => new SelectListItem(AdminUi.Label(s), s.ToString())).ToList();
        vm.Technicians = await TechniciansAsync();

        var checks = await Db.Set<FeasibilityCheck>().AsNoTracking()
            .Where(f => f.OrderId == id).OrderByDescending(f => f.CheckedAt).ToListAsync();
        var history = await Db.Set<OrderStatusHistory>().AsNoTracking()
            .Where(h => h.OrderId == id).OrderBy(h => h.ChangedAt).ToListAsync();

        var techIds = checks.Select(c => (int?)c.TechnicianId).Distinct().ToList();
        var techNames = await Db.Set<Employee>().AsNoTracking()
            .Where(e => techIds.Contains(e.EmployeeId)).ToDictionaryAsync(e => e.EmployeeId, e => e.FullName);
        var userIds = history.Select(h => h.ChangedByUserId).Distinct().ToList();
        var userNames = await Db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.UserId)).ToDictionaryAsync(u => u.UserId, u => u.Username);

        vm.Checks = checks.Select(c => new CheckRow(c.CheckedAt, c.DistanceKm, c.ServerAvailable, c.IsFeasible, c.Remarks,
            techNames.TryGetValue(c.TechnicianId, out var tn) ? tn : "unknown")).ToList();
        vm.History = history.Select(h => new HistoryRow(h.ChangedAt, Convert.ToString(h.OldStatus),
            Convert.ToString(h.NewStatus) ?? "",
            userNames.TryGetValue(h.ChangedByUserId, out var un) ? un : "unknown", h.Remarks)).ToList();

        vm.Accounts = await ToConnectionRows(Db.Set<Connection>().AsNoTracking().Where(c => c.OrderId == id))
            .OrderBy(c => c.AccountId).ToListAsync();
        return vm;
    }
}
