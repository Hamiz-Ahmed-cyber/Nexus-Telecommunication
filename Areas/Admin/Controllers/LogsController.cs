using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

public class LogsController : AdminBaseController
{
    private const int PageSize = 25;

    public LogsController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index(string? q, string? entityType, DateTime? from, DateTime? to, int page = 1)
    {
        var query = Db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a => a.Username.Contains(term) || a.Action.Contains(term)
                || (a.EntityId != null && a.EntityId.Contains(term))
                || (a.Details != null && a.Details.Contains(term)));
        }
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(a => a.EntityType == entityType);
        if (from.HasValue) query = query.Where(a => a.CreatedAt >= from.Value.Date);
        if (to.HasValue) query = query.Where(a => a.CreatedAt < to.Value.Date.AddDays(1));

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await query.OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(a => new AuditRow
            {
                CreatedAt = a.CreatedAt, Username = a.Username, Action = a.Action,
                EntityType = a.EntityType, EntityId = a.EntityId, Details = a.Details, IpAddress = a.IpAddress
            }).ToListAsync();

        var types = await Db.AuditLogs.AsNoTracking().Select(a => a.EntityType).Distinct().OrderBy(t => t).ToListAsync();

        var vm = new LogListVm
        {
            Rows = rows, Q = q, EntityType = entityType, From = from, To = to,
            EntityTypes = types.Select(t => new SelectListItem(t, t)).ToList(),
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Logs",
                Query = new Dictionary<string, string?>
                {
                    ["q"] = q, ["entityType"] = entityType,
                    ["from"] = from?.ToString("yyyy-MM-dd"), ["to"] = to?.ToString("yyyy-MM-dd")
                }
            }
        };
        ViewData["Title"] = "Audit log";
        ViewData["Subtitle"] = "Who changed what, and when. Times are UTC.";
        return View(vm);
    }
}
