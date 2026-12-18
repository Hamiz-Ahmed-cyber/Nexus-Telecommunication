using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Areas.Technical.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Technical.Controllers;

public class ConnectionsController : TechnicalBaseController
{
    private const int PageSize = 15;

    public ConnectionsController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ---------------------------------------------------------------- list
    public async Task<IActionResult> Index(string? q, string? status, int page = 1)
    {
        var query = Db.Set<Connection>().AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.AccountId.Contains(term) || c.OrderId.Contains(term)
                || c.Customer.FullName.Contains(term));
        }
        if (Enum.TryParse<ConnectionStatus>(status, out var st)) query = query.Where(c => c.Status == st);

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await ToConnectionRows(query).OrderByDescending(c => c.ActivatedAt)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        var vm = new ConnectionListVm
        {
            Rows = rows, Q = q, Status = status,
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Connections",
                Query = new Dictionary<string, string?> { ["q"] = q, ["status"] = status }
            }
        };
        ViewData["Title"] = "Connections";
        ViewData["Subtitle"] = "Activate after installation, deactivate on request.";
        return View(vm);
    }

    // ------------------------------------------------------------- details
    public async Task<IActionResult> Details(string id)
    {
        var row = await ToConnectionRows(Db.Set<Connection>().AsNoTracking().Where(c => c.AccountId == id))
            .FirstOrDefaultAsync();
        if (row is null) return NotFound();

        var order = await Db.Orders.AsNoTracking().Where(o => o.OrderId == row.OrderId)
            .Select(o => new { o.InstallationAddress, o.Status, Phone = o.Customer.Phone }).FirstAsync();

        var vm = new ConnectionDetailsVm
        {
            Connection = row, Phone = order.Phone,
            InstallationAddress = order.InstallationAddress, OrderStatus = order.Status
        };
        ViewData["Title"] = "Account " + id;
        ViewData["Subtitle"] = "Connection details and actions.";
        return View(vm);
    }

    // ------------------------------------------------------------ activate
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(string id, string? returnTo)
    {
        var conn = await Db.Set<Connection>().FirstOrDefaultAsync(c => c.AccountId == id);
        if (conn is null) return NotFound();

        if (conn.Status == ConnectionStatus.Active)
            return Done(returnTo, conn.OrderId, id, error: "This connection is already active.");

        ActivateOne(conn);
        await CompleteOrderIfAllActiveAsync(conn.OrderId);
        await Db.SaveChangesAsync();

        return Done(returnTo, conn.OrderId, id, ok: $"Account {id} is now active.");
    }

    /// <summary>Activates every inactive connection of an order in one go.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ActivateAll(string orderId)
    {
        var pending = await Db.Set<Connection>()
            .Where(c => c.OrderId == orderId && c.Status == ConnectionStatus.Inactive).ToListAsync();
        if (pending.Count == 0)
        {
            TempData["FlashError"] = "There is nothing to activate on this order.";
            return RedirectToAction("Details", "Orders", new { id = orderId });
        }

        foreach (var c in pending) ActivateOne(c);
        await CompleteOrderIfAllActiveAsync(orderId);
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"{pending.Count} connection(s) activated.";
        return RedirectToAction("Details", "Orders", new { id = orderId });
    }

    // ---------------------------------------------------------- deactivate
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(string id, string? reason, string? returnTo)
    {
        var conn = await Db.Set<Connection>().FirstOrDefaultAsync(c => c.AccountId == id);
        if (conn is null) return NotFound();

        if (conn.Status != ConnectionStatus.Active)
            return Done(returnTo, conn.OrderId, id, error: "Only an active connection can be deactivated.");
        if (string.IsNullOrWhiteSpace(reason))
            return Done(returnTo, conn.OrderId, id, error: "Write a short reason before deactivating.");

        conn.Status = ConnectionStatus.Inactive;
        conn.DeactivatedAt = DateTime.UtcNow;
        Audit.Record("Connection.Deactivated", "Connection", id, reason.Trim());
        await Db.SaveChangesAsync();

        return Done(returnTo, conn.OrderId, id, ok: $"Account {id} was deactivated.");
    }

    // ------------------------------------------------------------- helpers
    private void ActivateOne(Connection conn)
    {
        conn.Status = ConnectionStatus.Active;
        conn.ActivatedAt = DateTime.UtcNow;
        conn.DeactivatedAt = null;
        Audit.Record("Connection.Activated", "Connection", conn.AccountId, "Order " + conn.OrderId);
    }

    /// <summary>
    /// When the last connection of a Provisioning order goes live, the order is Completed.
    /// The connections changed in this request are tracked but not saved yet. Loading them again
    /// returns those same tracked objects with their new in-memory status, so one check covers
    /// both the ones just activated and the ones activated earlier.
    /// </summary>
    private async Task CompleteOrderIfAllActiveAsync(string orderId)
    {
        var order = await Db.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId);
        if (order is null || order.Status != OrderStatus.Provisioning) return;

        var all = await Db.Set<Connection>().Where(c => c.OrderId == orderId).ToListAsync();
        if (all.Any(c => c.Status != ConnectionStatus.Active)) return;

        order.Status = OrderStatus.Completed;
        AddHistory(orderId, OrderStatus.Provisioning, OrderStatus.Completed, "All connections are active");
        Audit.Record("Order.Completed", "Order", orderId, "All connections active");
    }

    private IActionResult Done(string? returnTo, string orderId, string accountId, string? ok = null, string? error = null)
    {
        if (ok is not null) TempData["Flash"] = ok;
        if (error is not null) TempData["FlashError"] = error;
        return returnTo == "order"
            ? RedirectToAction("Details", "Orders", new { id = orderId })
            : RedirectToAction(nameof(Details), new { id = accountId });
    }
}
