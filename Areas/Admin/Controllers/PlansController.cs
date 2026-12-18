using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>
/// Plans and their prices. The rates are read by the Accounts billing run, so:
/// - which billing modes a plan may use depends on its connection type (see PlanRules);
/// - once a plan has orders or connections its type and billing mode are frozen, because changing them
///   would change what existing customers are billed. Rates may still change (they affect future bills only).
/// </summary>
public class PlansController : AdminBaseController
{
    public PlansController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index(int? typeId, string? status)
    {
        var query = Db.Set<Plan>().AsNoTracking().AsQueryable();
        if (typeId is int t) query = query.Where(p => p.ConnectionTypeId == t);
        if (status == "active") query = query.Where(p => p.IsActive == true);
        if (status == "inactive") query = query.Where(p => p.IsActive != true);

        var rows = await query.OrderBy(p => p.ConnectionTypeId).ThenBy(p => p.PlanName)
            .Select(p => new AdmPlanRow
            {
                PlanId = p.PlanId,
                TypeCode = p.ConnectionType.Code,
                TypeName = p.ConnectionType.Name,
                PlanName = p.PlanName,
                BillingMode = p.BillingMode,
                BaseRate = p.BaseRate,
                LocalRate = p.LocalCallRate,
                StdRate = p.StdCallRate,
                IsActive = p.IsActive == true,
                Orders = Db.Orders.Count(o => o.PlanId == p.PlanId),
                Connections = Db.Set<Connection>().Count(c => c.PlanId == p.PlanId)
            }).ToListAsync();

        var types = await Db.Set<ConnectionType>().AsNoTracking().OrderBy(x => x.ConnectionTypeId).ToListAsync();

        var vm = new AdmPlanListVm
        {
            Rows = rows, TypeId = typeId, Status = status,
            Types = types.Select(x => new SelectListItem(x.Name, x.ConnectionTypeId.ToString())).ToList(),
            Deposits = types.Select(x => new AdmDepositRow(x.Name, x.SecurityDeposit)).ToList()
        };
        ViewData["Title"] = "Plans & pricing";
        ViewData["Subtitle"] = "What customers can order, and what it costs.";
        return View(vm);
    }

    // --------------------------------------------------------------- create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new AdmPlanForm();
        await FillListsAsync(vm);
        ViewData["Title"] = "New plan";
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdmPlanForm vm)
    {
        var typeCode = await ValidateAsync(vm);
        if (!ModelState.IsValid)
        {
            await FillListsAsync(vm);
            ViewData["Title"] = "New plan";
            return View("Form", vm);
        }

        var plan = new Plan { ConnectionTypeId = vm.ConnectionTypeId, PlanName = vm.PlanName.Trim(), BillingMode = vm.BillingMode };
        ApplyRates(plan, vm);
        plan.IsActive = vm.IsActive;
        Db.Set<Plan>().Add(plan);
        await Db.SaveChangesAsync();
        Audit.Record("Plan.Created", "Plan", plan.PlanId.ToString(),
            $"{plan.PlanName} ({typeCode}, {plan.BillingMode}, {AdminUi.Money(plan.BaseRate)})");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Added plan {plan.PlanName}.";
        return RedirectToAction(nameof(Index));
    }

    // ----------------------------------------------------------------- edit
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await Db.Set<Plan>().AsNoTracking().FirstOrDefaultAsync(x => x.PlanId == id);
        if (p is null) return NotFound();

        var vm = new AdmPlanForm
        {
            PlanId = p.PlanId, ConnectionTypeId = p.ConnectionTypeId, PlanName = p.PlanName, BillingMode = p.BillingMode,
            BaseRate = p.BaseRate, LocalCallRate = p.LocalCallRate, StdCallRate = p.StdCallRate, IsActive = p.IsActive == true,
            Locked = await IsUsedAsync(id)
        };
        await FillListsAsync(vm);
        ViewData["Title"] = "Edit " + p.PlanName;
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdmPlanForm vm)
    {
        var plan = await Db.Set<Plan>().FirstOrDefaultAsync(x => x.PlanId == vm.PlanId);
        if (plan is null) return NotFound();

        vm.Locked = await IsUsedAsync(plan.PlanId);
        if (vm.Locked)
        {
            // The disabled fields are not posted back. Keep what the plan already has.
            vm.ConnectionTypeId = plan.ConnectionTypeId;
            vm.BillingMode = plan.BillingMode;
            ModelState.Remove(nameof(vm.ConnectionTypeId));
            ModelState.Remove(nameof(vm.BillingMode));
        }

        await ValidateAsync(vm);
        if (!ModelState.IsValid)
        {
            await FillListsAsync(vm);
            ViewData["Title"] = "Edit " + plan.PlanName;
            return View("Form", vm);
        }

        var changes = new List<string>();
        if (plan.BaseRate != vm.BaseRate) changes.Add($"rate {AdminUi.Money(plan.BaseRate)} -> {AdminUi.Money(vm.BaseRate)}");
        if (plan.LocalCallRate != vm.LocalCallRate || plan.StdCallRate != vm.StdCallRate) changes.Add("call rates changed");
        if (plan.BillingMode != vm.BillingMode) changes.Add($"mode {plan.BillingMode} -> {vm.BillingMode}");
        if ((plan.IsActive == true) != vm.IsActive) changes.Add(vm.IsActive ? "activated" : "deactivated");

        plan.ConnectionTypeId = vm.ConnectionTypeId;
        plan.PlanName = vm.PlanName.Trim();
        plan.BillingMode = vm.BillingMode;
        ApplyRates(plan, vm);
        plan.IsActive = vm.IsActive;

        Audit.Record("Plan.Edited", "Plan", plan.PlanId.ToString(),
            plan.PlanName + (changes.Count > 0 ? ": " + string.Join("; ", changes) : ""));
        await Db.SaveChangesAsync();

        TempData["Flash"] = "Saved " + plan.PlanName + ".";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------- quick on/off switch
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool active)
    {
        var plan = await Db.Set<Plan>().FirstOrDefaultAsync(x => x.PlanId == id);
        if (plan is null) return NotFound();

        plan.IsActive = active;
        Audit.Record(active ? "Plan.Activated" : "Plan.Deactivated", "Plan", id.ToString(), plan.PlanName);
        await Db.SaveChangesAsync();
        TempData["Flash"] = active ? $"{plan.PlanName} can be ordered again." : $"{plan.PlanName} is hidden from new orders.";
        return RedirectToAction(nameof(Index));
    }

    // --------------------------------------------------------------- delete
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var plan = await Db.Set<Plan>().FirstOrDefaultAsync(x => x.PlanId == id);
        if (plan is null) return NotFound();

        if (await IsUsedAsync(id))
        {
            TempData["FlashError"] = $"{plan.PlanName} has orders or connections, so it cannot be deleted. Deactivate it instead.";
            return RedirectToAction(nameof(Index));
        }

        Db.Set<Plan>().Remove(plan);
        Audit.Record("Plan.Deleted", "Plan", id.ToString(), plan.PlanName);
        await Db.SaveChangesAsync();
        TempData["Flash"] = $"Deleted plan {plan.PlanName}.";
        return RedirectToAction(nameof(Index));
    }

    // -------------------------------------------------------------- helpers
    private async Task<bool> IsUsedAsync(int planId) =>
        await Db.Orders.AnyAsync(o => o.PlanId == planId) || await Db.Set<Connection>().AnyAsync(c => c.PlanId == planId);

    /// <summary>Checks the form against the rules. Returns the connection type's code (D/B/T) when the type is valid.</summary>
    private async Task<string?> ValidateAsync(AdmPlanForm vm)
    {
        var type = await Db.Set<ConnectionType>().AsNoTracking().FirstOrDefaultAsync(t => t.ConnectionTypeId == vm.ConnectionTypeId);
        if (type is null)
        {
            ModelState.AddModelError(nameof(vm.ConnectionTypeId), "Choose a connection type.");
            return null;
        }

        var allowed = PlanRules.ModesFor(type.Code);
        if (!allowed.Contains(vm.BillingMode))
            ModelState.AddModelError(nameof(vm.BillingMode),
                $"{type.Name} plans can use: {string.Join(", ", allowed.Select(PlanRules.Label))}.");

        if (vm.BillingMode == PlanRules.LandlineRental)
        {
            if (vm.LocalCallRate is null) ModelState.AddModelError(nameof(vm.LocalCallRate), "Enter the local call rate per minute.");
            if (vm.StdCallRate is null) ModelState.AddModelError(nameof(vm.StdCallRate), "Enter the STD call rate per minute.");
        }

        var name = (vm.PlanName ?? "").Trim();
        if (await Db.Set<Plan>().AnyAsync(p => p.ConnectionTypeId == vm.ConnectionTypeId && p.PlanName == name && p.PlanId != vm.PlanId))
            ModelState.AddModelError(nameof(vm.PlanName), "This connection type already has a plan with this name.");

        return type.Code;
    }

    /// <summary>Call rates only exist for landlines; for every other mode they are cleared.</summary>
    private static void ApplyRates(Plan plan, AdmPlanForm vm)
    {
        plan.BaseRate = vm.BaseRate;
        var landline = vm.BillingMode == PlanRules.LandlineRental;
        plan.LocalCallRate = landline ? vm.LocalCallRate : null;
        plan.StdCallRate = landline ? vm.StdCallRate : null;
    }

    private async Task FillListsAsync(AdmPlanForm vm)
    {
        var types = await Db.Set<ConnectionType>().AsNoTracking().OrderBy(t => t.ConnectionTypeId).ToListAsync();
        vm.Types = types.Select(t => new SelectListItem(t.Name, t.ConnectionTypeId.ToString())).ToList();
        vm.TypeCodes = types.ToDictionary(t => t.ConnectionTypeId, t => t.Code);
        vm.TypeName = types.FirstOrDefault(t => t.ConnectionTypeId == vm.ConnectionTypeId)?.Name ?? "";
        vm.Modes = PlanRules.AllModes.Select(m => new SelectListItem(PlanRules.Label(m), m)).ToList();
    }
}
