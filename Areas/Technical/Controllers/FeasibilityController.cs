using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Areas.Technical.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Technical.Controllers;

public class FeasibilityController : TechnicalBaseController
{
    private const int PageSize = 15;

    public FeasibilityController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ------------------------------------------------------------- history
    public async Task<IActionResult> Index(string? q, string? verdict, int page = 1)
    {
        var query = Db.Set<FeasibilityCheck>().AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(f => f.OrderId.Contains(term) || f.Order.Customer.FullName.Contains(term));
        }
        if (verdict == "feasible") query = query.Where(f => f.IsFeasible);
        if (verdict == "notfeasible") query = query.Where(f => !f.IsFeasible);

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await query.OrderByDescending(f => f.CheckedAt)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(f => new CheckListRow
            {
                CheckedAt = f.CheckedAt, OrderId = f.OrderId, CustomerName = f.Order.Customer.FullName,
                DistanceKm = f.DistanceKm, ServerAvailable = f.ServerAvailable, IsFeasible = f.IsFeasible,
                Remarks = f.Remarks,
                Technician = Db.Set<Employee>().Where(e => e.EmployeeId == f.TechnicianId)
                    .Select(e => e.FullName).FirstOrDefault() ?? "unknown"
            }).ToListAsync();

        var vm = new CheckListVm
        {
            Rows = rows, Q = q, Verdict = verdict,
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Feasibility",
                Query = new Dictionary<string, string?> { ["q"] = q, ["verdict"] = verdict }
            }
        };
        ViewData["Title"] = "Feasibility checks";
        ViewData["Subtitle"] = "Every check done by the field team.";
        return View(vm);
    }

    // -------------------------------------------------------------- create
    [HttpGet]
    public async Task<IActionResult> Create(string orderId)
    {
        var vm = await BuildFormAsync(orderId);
        if (vm is null) return NotFound();

        var status = await Db.Orders.Where(o => o.OrderId == orderId).Select(o => o.Status).FirstAsync();
        if (!TechnicalFlow.CanCheckFeasibility(status))
        {
            TempData["FlashError"] = "This order is past the feasibility stage.";
            return RedirectToAction("Details", "Orders", new { id = orderId });
        }

        ViewData["Title"] = "Feasibility check";
        ViewData["Subtitle"] = "Visit or survey the site, then record what you found.";
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FeasibilityFormVm vm)
    {
        var order = await Db.Orders.FirstOrDefaultAsync(o => o.OrderId == vm.OrderId);
        if (order is null) return NotFound();

        if (!TechnicalFlow.CanCheckFeasibility(order.Status))
        {
            TempData["FlashError"] = "This order is past the feasibility stage.";
            return RedirectToAction("Details", "Orders", new { id = vm.OrderId });
        }

        var feasible = vm.Verdict == "feasible";
        if (vm.Verdict != "feasible" && vm.Verdict != "notfeasible")
            ModelState.AddModelError(nameof(vm.Verdict), "Choose a verdict.");
        // The brief's rule: a connection needs a free port on the server. No server, no "feasible".
        if (feasible && !vm.ServerAvailable)
            ModelState.AddModelError(nameof(vm.Verdict), "An order cannot be feasible when no server is available.");
        if (vm.Verdict == "notfeasible" && string.IsNullOrWhiteSpace(vm.Remarks))
            ModelState.AddModelError(nameof(vm.Remarks), "Say why it is not feasible.");

        if (!ModelState.IsValid)
        {
            var again = await BuildFormAsync(vm.OrderId);
            vm.CustomerName = again!.CustomerName;
            vm.InstallationAddress = again.InstallationAddress;
            vm.TypeName = again.TypeName;
            vm.CustomerCity = again.CustomerCity;
            ViewData["Title"] = "Feasibility check";
            return View(vm);
        }

        var old = order.Status;
        var newStatus = feasible ? OrderStatus.Feasible : OrderStatus.NotFeasible;

        Db.Set<FeasibilityCheck>().Add(new FeasibilityCheck
        {
            OrderId = order.OrderId,
            TechnicianId = Staff.EmployeeId,
            DistanceKm = vm.DistanceKm,
            ServerAvailable = vm.ServerAvailable,
            IsFeasible = feasible,
            Remarks = string.IsNullOrWhiteSpace(vm.Remarks) ? null : vm.Remarks.Trim(),
            CheckedAt = DateTime.UtcNow
        });
        order.Status = newStatus;
        AddHistory(order.OrderId, old, newStatus,
            $"Feasibility check: {vm.DistanceKm:0.##} km, server {(vm.ServerAvailable ? "available" : "not available")}");
        Audit.Record("Feasibility.Recorded", "Order", order.OrderId, $"{newStatus}, {vm.DistanceKm:0.##} km");

        // One save: the check, the new status, the history row and the audit row all succeed or all fail.
        await Db.SaveChangesAsync();

        TempData["Flash"] = feasible
            ? "Marked feasible. You can now provision the connection."
            : "Marked not feasible. The customer will be told.";
        return RedirectToAction("Details", "Orders", new { id = order.OrderId });
    }

    private async Task<FeasibilityFormVm?> BuildFormAsync(string orderId) =>
        await Db.Orders.AsNoTracking().Where(o => o.OrderId == orderId)
            .Select(o => new FeasibilityFormVm
            {
                OrderId = o.OrderId, CustomerName = o.Customer.FullName,
                InstallationAddress = o.InstallationAddress, TypeName = o.ConnectionType.Name,
                CustomerCity = o.Customer.City.CityName
            }).FirstOrDefaultAsync();
}
