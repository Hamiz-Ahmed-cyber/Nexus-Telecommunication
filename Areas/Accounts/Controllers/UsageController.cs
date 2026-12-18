using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Accounts.ViewModels;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Accounts.Controllers;

/// <summary>
/// Monthly usage (hours, or landline minutes) that feeds the bill.
/// Only connections whose plan is billed by usage are listed: Hourly and LandlineRental.
/// </summary>
public class UsageController : AccountsBaseController
{
    private const int PageSize = 20;

    public UsageController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index(string? month, string? q, int page = 1)
    {
        var thisMonth = new DateOnly(LocalToday().Year, LocalToday().Month, 1);
        var m = ParseMonth(month) ?? thisMonth;

        var conns = Db.Set<Connection>().AsNoTracking()
            .Where(c => c.Status == ConnectionStatus.Active
                && (c.Plan.BillingMode == "Hourly" || c.Plan.BillingMode == "LandlineRental"));

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            conns = conns.Where(c => c.AccountId.Contains(term) || c.Customer.FullName.Contains(term));
        }

        var total = await conns.CountAsync();
        page = Math.Max(1, page);

        var page_ = await conns.OrderBy(c => c.AccountId).Skip((page - 1) * PageSize).Take(PageSize)
            .Select(c => new
            {
                c.AccountId, Customer = c.Customer.FullName, c.Plan.PlanName, c.Plan.BillingMode
            }).ToListAsync();

        var ids = page_.Select(x => x.AccountId).ToList();
        var records = await Db.Set<UsageRecord>().AsNoTracking()
            .Where(u => u.UsageMonth == m && ids.Contains(u.AccountId))
            .ToDictionaryAsync(u => u.AccountId);

        var rows = page_.Select(x =>
        {
            records.TryGetValue(x.AccountId, out var u);
            return new UsageRow
            {
                AccountId = x.AccountId, CustomerName = x.Customer, PlanName = x.PlanName, BillingMode = x.BillingMode,
                HasRecord = u is not null, Hours = u?.HoursUsed ?? 0m,
                LocalMinutes = u?.LocalMinutes ?? 0, StdMinutes = u?.StdMinutes ?? 0
            };
        }).ToList();

        var vm = new UsageListVm
        {
            Rows = rows, Month = MonthText(m), Q = q,
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Usage",
                Query = new Dictionary<string, string?> { ["month"] = MonthText(m), ["q"] = q }
            }
        };
        ViewData["Title"] = "Monthly usage";
        ViewData["Subtitle"] = "Enter hours or minutes before generating the month's invoices.";
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string accountId, string month)
    {
        var m = ParseMonth(month);
        if (m is null) return RedirectToAction(nameof(Index));

        var vm = await BuildFormAsync(accountId, m.Value);
        if (vm is null) return NotFound();

        var rec = await Db.Set<UsageRecord>().AsNoTracking()
            .FirstOrDefaultAsync(u => u.AccountId == accountId && u.UsageMonth == m.Value);
        if (rec is not null)
        {
            vm.Hours = rec.HoursUsed; vm.LocalMinutes = rec.LocalMinutes; vm.StdMinutes = rec.StdMinutes;
        }
        ViewData["Title"] = "Usage for " + accountId;
        ViewData["Subtitle"] = AccUi.Month(m.Value);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UsageFormVm vm)
    {
        var m = ParseMonth(vm.Month);
        if (m is null) return RedirectToAction(nameof(Index));
        if (m > new DateOnly(LocalToday().Year, LocalToday().Month, 1))
            ModelState.AddModelError("", "Usage cannot be entered for a future month.");

        var shown = await BuildFormAsync(vm.AccountId, m.Value);
        if (shown is null) return NotFound();
        vm.CustomerName = shown.CustomerName; vm.PlanName = shown.PlanName; vm.BillingMode = shown.BillingMode;

        // An invoice already exists for this month: changing usage now would not change the bill.
        if (await Db.Set<Invoice>().AnyAsync(i => i.AccountId == vm.AccountId && i.BillingMonth == m.Value))
            ModelState.AddModelError("", "This month is already invoiced, so its usage is locked.");

        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "Usage for " + vm.AccountId;
            ViewData["Subtitle"] = AccUi.Month(m.Value);
            return View(vm);
        }

        var rec = await Db.Set<UsageRecord>().FirstOrDefaultAsync(u => u.AccountId == vm.AccountId && u.UsageMonth == m.Value);
        if (rec is null)
        {
            rec = new UsageRecord { AccountId = vm.AccountId, UsageMonth = m.Value };
            Db.Set<UsageRecord>().Add(rec);
        }
        // Store only what this plan uses, so the other columns stay 0.
        rec.HoursUsed = vm.UsesHours ? Math.Round(vm.Hours, 2) : 0m;
        rec.LocalMinutes = vm.UsesMinutes ? vm.LocalMinutes : 0;
        rec.StdMinutes = vm.UsesMinutes ? vm.StdMinutes : 0;

        Audit.Record("Usage.Saved", "Connection", vm.AccountId,
            $"{MonthText(m.Value)}: {rec.HoursUsed} h, {rec.LocalMinutes} local min, {rec.StdMinutes} STD min");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Usage saved for {vm.AccountId}, {AccUi.Month(m.Value)}.";
        return RedirectToAction(nameof(Index), new { month = MonthText(m.Value) });
    }

    private async Task<UsageFormVm?> BuildFormAsync(string accountId, DateOnly m)
    {
        var c = await Db.Set<Connection>().AsNoTracking().Where(x => x.AccountId == accountId)
            .Select(x => new { x.AccountId, Customer = x.Customer.FullName, x.Plan.PlanName, x.Plan.BillingMode })
            .FirstOrDefaultAsync();
        if (c is null || (c.BillingMode != "Hourly" && c.BillingMode != "LandlineRental")) return null;
        return new UsageFormVm
        {
            AccountId = c.AccountId, Month = MonthText(m),
            CustomerName = c.Customer, PlanName = c.PlanName, BillingMode = c.BillingMode
        };
    }
}
