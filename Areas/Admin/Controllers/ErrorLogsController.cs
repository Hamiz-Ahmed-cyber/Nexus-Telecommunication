using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>Unhandled exceptions saved by ErrorLoggingMiddleware, so problems can be found without opening Visual Studio.</summary>
public class ErrorLogsController : AdminBaseController
{
    private const int PageSize = 15;
    private const int KeepResolvedDays = 30;

    public ErrorLogsController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index(string? q, string? status, int page = 1)
    {
        var query = Db.ErrorLogs.AsNoTracking().AsQueryable();

        if (status == "resolved") query = query.Where(e => e.IsResolved);
        else if (status != "all") { status = "open"; query = query.Where(e => !e.IsResolved); }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(e => e.Message.Contains(term) || e.Path.Contains(term) || e.ExceptionType.Contains(term));
        }

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await query.OrderByDescending(e => e.OccurredAt)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(e => new AdmErrorRow
            {
                ErrorLogId = e.ErrorLogId, OccurredAt = e.OccurredAt, Path = e.Path, HttpMethod = e.HttpMethod,
                ExceptionType = e.ExceptionType, Message = e.Message, Username = e.Username, IsResolved = e.IsResolved
            }).ToListAsync();

        var cutoff = DateTime.UtcNow.AddDays(-KeepResolvedDays);
        var vm = new AdmErrorListVm
        {
            Rows = rows, Q = q, Status = status,
            OpenCount = await Db.ErrorLogs.CountAsync(e => !e.IsResolved),
            ResolvedOldCount = await Db.ErrorLogs.CountAsync(e => e.IsResolved && e.OccurredAt < cutoff),
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "ErrorLogs",
                Query = new Dictionary<string, string?> { ["q"] = q, ["status"] = status }
            }
        };
        ViewData["Title"] = "Error log";
        ViewData["Subtitle"] = "Problems the site ran into while serving visitors.";
        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var e = await Db.ErrorLogs.AsNoTracking().FirstOrDefaultAsync(x => x.ErrorLogId == id);
        if (e is null) return NotFound();

        ViewData["Title"] = "Error #" + e.ErrorLogId;
        return View(new AdmErrorDetailsVm
        {
            Row = new AdmErrorRow
            {
                ErrorLogId = e.ErrorLogId, OccurredAt = e.OccurredAt, Path = e.Path, HttpMethod = e.HttpMethod,
                ExceptionType = e.ExceptionType, Message = e.Message, Username = e.Username, IsResolved = e.IsResolved
            },
            StackTrace = e.StackTrace, IpAddress = e.IpAddress
        });
    }

    // -------------------------------------------------------- mark fixed
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetResolved(int id, bool resolved, string? returnTo)
    {
        var e = await Db.ErrorLogs.FirstOrDefaultAsync(x => x.ErrorLogId == id);
        if (e is null) return NotFound();

        e.IsResolved = resolved;
        Audit.Record(resolved ? "ErrorLog.Resolved" : "ErrorLog.Reopened", "ErrorLog", id.ToString(), e.ExceptionType);
        await Db.SaveChangesAsync();

        return returnTo == "list" ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResolveAll()
    {
        var count = await Db.ErrorLogs.Where(e => !e.IsResolved)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.IsResolved, true));
        if (count > 0)
        {
            Audit.Record("ErrorLog.ResolvedAll", "ErrorLog", null, $"{count} entries");
            await Db.SaveChangesAsync();
        }
        TempData["Flash"] = $"Marked {count} entr{(count == 1 ? "y" : "ies")} as resolved.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------- clean-up
    /// <summary>Deletes only entries that are already resolved AND older than 30 days. Open errors are never deleted.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Purge()
    {
        var cutoff = DateTime.UtcNow.AddDays(-KeepResolvedDays);
        var count = await Db.ErrorLogs.Where(e => e.IsResolved && e.OccurredAt < cutoff).ExecuteDeleteAsync();
        Audit.Record("ErrorLog.Purged", "ErrorLog", null, $"{count} entries older than {KeepResolvedDays} days");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Deleted {count} old resolved entr{(count == 1 ? "y" : "ies")}.";
        return RedirectToAction(nameof(Index));
    }

    // -------------------------------------------------------------- test
    /// <summary>Raises an error on purpose, so you can watch it appear in the log (and show it in the viva).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SimulateError()
    {
        throw new InvalidOperationException("Test error raised on purpose from Admin > Error log. Safe to ignore.");
    }
}
