using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>
/// Modems and routers. Stock is not typed over: it changes only through Adjust (restock or write-off),
/// and through provisioning, which lowers it. Every adjustment is written to the audit log.
/// </summary>
public class EquipmentController : AdminBaseController
{
    private const int PageSize = 15;
    private static readonly string[] Types = { "Modem", "Router" };

    public EquipmentController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ----------------------------------------------------------------- list
    public async Task<IActionResult> Index(string? q, string? type, int? vendorId, bool lowOnly = false, int page = 1)
    {
        var query = Db.Set<Equipment>().AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(e => e.Model.Contains(term) || e.Vendor.Name.Contains(term));
        }
        if (type is "Modem" or "Router") query = query.Where(e => e.EquipmentType == type);
        if (vendorId is int vid) query = query.Where(e => e.VendorId == vid);
        if (lowOnly) query = query.Where(e => e.QuantityInStock < AdmStock.LowLevel);

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await query.OrderBy(e => e.EquipmentType).ThenBy(e => e.Model)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(e => new AdmEquipmentRow
            {
                EquipmentId = e.EquipmentId,
                Type = e.EquipmentType,
                Model = e.Model,
                Vendor = e.Vendor.Name,
                UnitPrice = e.UnitPrice,
                MonthlyCharge = e.MonthlyCharge,
                Stock = e.QuantityInStock,
                InUse = Db.Set<Connection>().Count(c => c.EquipmentId == e.EquipmentId)
            }).ToListAsync();

        var vm = new AdmEquipmentListVm
        {
            Rows = rows, Q = q, Type = type, VendorId = vendorId, LowOnly = lowOnly,
            TotalUnits = await Db.Set<Equipment>().SumAsync(e => (int?)e.QuantityInStock) ?? 0,
            LowCount = await Db.Set<Equipment>().CountAsync(e => e.QuantityInStock < AdmStock.LowLevel),
            Vendors = await VendorListAsync(),
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Equipment",
                Query = new Dictionary<string, string?>
                {
                    ["q"] = q, ["type"] = type, ["vendorId"] = vendorId?.ToString(),
                    ["lowOnly"] = lowOnly ? "true" : null
                }
            }
        };
        ViewData["Title"] = "Equipment stock";
        ViewData["Subtitle"] = "Modems and routers, with what is on the shelf.";
        return View(vm);
    }

    // --------------------------------------------------------------- create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new AdmEquipmentForm { Vendors = await VendorListAsync() };
        ViewData["Title"] = "New equipment";
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdmEquipmentForm vm)
    {
        await ValidateAsync(vm);
        if (!ModelState.IsValid)
        {
            vm.Vendors = await VendorListAsync();
            ViewData["Title"] = "New equipment";
            return View("Form", vm);
        }

        var e = new Equipment
        {
            VendorId = vm.VendorId, EquipmentType = vm.EquipmentType, Model = vm.Model.Trim(),
            UnitPrice = vm.UnitPrice, MonthlyCharge = vm.MonthlyCharge, QuantityInStock = vm.QuantityInStock
        };
        Db.Set<Equipment>().Add(e);
        await Db.SaveChangesAsync();
        Audit.Record("Equipment.Created", "Equipment", e.EquipmentId.ToString(),
            $"{e.EquipmentType} {e.Model}, {e.QuantityInStock} units");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Added {e.Model}.";
        return RedirectToAction(nameof(Index));
    }

    // ----------------------------------------------------------------- edit
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var e = await Db.Set<Equipment>().AsNoTracking().FirstOrDefaultAsync(x => x.EquipmentId == id);
        if (e is null) return NotFound();

        var vm = new AdmEquipmentForm
        {
            EquipmentId = e.EquipmentId, VendorId = e.VendorId, EquipmentType = e.EquipmentType, Model = e.Model,
            UnitPrice = e.UnitPrice, MonthlyCharge = e.MonthlyCharge, CurrentStock = e.QuantityInStock,
            Vendors = await VendorListAsync()
        };
        ViewData["Title"] = "Edit " + e.Model;
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdmEquipmentForm vm)
    {
        var e = await Db.Set<Equipment>().FirstOrDefaultAsync(x => x.EquipmentId == vm.EquipmentId);
        if (e is null) return NotFound();

        ModelState.Remove(nameof(vm.QuantityInStock));      // stock is not edited here
        vm.CurrentStock = e.QuantityInStock;
        await ValidateAsync(vm);
        if (!ModelState.IsValid)
        {
            vm.Vendors = await VendorListAsync();
            ViewData["Title"] = "Edit " + e.Model;
            return View("Form", vm);
        }

        e.VendorId = vm.VendorId;
        e.EquipmentType = vm.EquipmentType;
        e.Model = vm.Model.Trim();
        e.UnitPrice = vm.UnitPrice;
        e.MonthlyCharge = vm.MonthlyCharge;
        Audit.Record("Equipment.Edited", "Equipment", e.EquipmentId.ToString(),
            $"{e.Model}: price {AdminUi.Money(e.UnitPrice)}, monthly {AdminUi.Money(e.MonthlyCharge)}");
        await Db.SaveChangesAsync();

        TempData["Flash"] = "Saved " + e.Model + ".";
        return RedirectToAction(nameof(Index));
    }

    // --------------------------------------------------------------- adjust
    /// <summary>Adds (positive) or removes (negative) units. A removal needs a reason and can never go below zero.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Adjust(int id, int delta, string? reason)
    {
        var item = await Db.Set<Equipment>().AsNoTracking().Where(e => e.EquipmentId == id)
            .Select(e => new { e.Model, e.QuantityInStock }).FirstOrDefaultAsync();
        if (item is null) return NotFound();

        if (delta == 0 || Math.Abs(delta) > 100000)
            return Fail("Enter a number of units between 1 and 100000 (use a minus sign to remove).");

        reason = (reason ?? "").Trim();
        if (delta < 0 && reason.Length < 3)
            return Fail("Say why units are being removed (damaged, lost, returned to vendor).");

        await using var tx = await Db.Database.BeginTransactionAsync();

        // One UPDATE that refuses to go below zero, even if provisioning lowers the stock at the same moment.
        var changed = await Db.Set<Equipment>()
            .Where(e => e.EquipmentId == id && e.QuantityInStock + delta >= 0)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.QuantityInStock, e => e.QuantityInStock + delta));
        if (changed == 0)
        {
            await tx.RollbackAsync();
            return Fail($"Only {item.QuantityInStock} unit(s) of {item.Model} are in stock, so {-delta} cannot be removed.");
        }

        Audit.Record(delta > 0 ? "Equipment.Restocked" : "Equipment.WrittenOff", "Equipment", id.ToString(),
            $"{item.Model}: {(delta > 0 ? "+" : "")}{delta}" + (reason.Length > 0 ? " (" + reason + ")" : ""));
        await Db.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["Flash"] = delta > 0
            ? $"Added {delta} unit(s) of {item.Model}."
            : $"Removed {-delta} unit(s) of {item.Model}.";
        return RedirectToAction(nameof(Index));
    }

    // --------------------------------------------------------------- delete
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var e = await Db.Set<Equipment>().FirstOrDefaultAsync(x => x.EquipmentId == id);
        if (e is null) return NotFound();

        if (await Db.Set<Connection>().AnyAsync(c => c.EquipmentId == id))
        {
            TempData["FlashError"] = $"{e.Model} is installed at customers' premises, so it cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        Db.Set<Equipment>().Remove(e);
        Audit.Record("Equipment.Deleted", "Equipment", id.ToString(), $"{e.EquipmentType} {e.Model}");
        await Db.SaveChangesAsync();
        TempData["Flash"] = $"Deleted {e.Model}.";
        return RedirectToAction(nameof(Index));
    }

    // -------------------------------------------------------------- helpers
    private IActionResult Fail(string message)
    {
        TempData["FlashError"] = message;
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(AdmEquipmentForm vm)
    {
        if (!Types.Contains(vm.EquipmentType))
            ModelState.AddModelError(nameof(vm.EquipmentType), "Choose Modem or Router.");
        if (vm.VendorId > 0 && !await Db.Set<Vendor>().AnyAsync(v => v.VendorId == vm.VendorId))
            ModelState.AddModelError(nameof(vm.VendorId), "Choose a vendor from the list.");

        var model = (vm.Model ?? "").Trim();
        if (await Db.Set<Equipment>().AnyAsync(e => e.Model == model && e.VendorId == vm.VendorId && e.EquipmentId != vm.EquipmentId))
            ModelState.AddModelError(nameof(vm.Model), "This vendor already has an item with this model name.");
    }

    private async Task<List<SelectListItem>> VendorListAsync() =>
        (await Db.Set<Vendor>().AsNoTracking().OrderBy(v => v.Name).ToListAsync())
            .Select(v => new SelectListItem(v.Name, v.VendorId.ToString())).ToList();
}
