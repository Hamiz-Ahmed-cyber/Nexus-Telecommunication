using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>Suppliers of modems and routers.</summary>
public class VendorsController : AdminBaseController
{
    public VendorsController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index()
    {
        var rows = await Db.Set<Vendor>().AsNoTracking().OrderBy(v => v.Name)
            .Select(v => new AdmVendorRow
            {
                VendorId = v.VendorId, Name = v.Name, ContactPerson = v.ContactPerson, Phone = v.Phone, Email = v.Email,
                Items = Db.Set<Equipment>().Count(e => e.VendorId == v.VendorId),
                Units = Db.Set<Equipment>().Where(e => e.VendorId == v.VendorId).Sum(e => (int?)e.QuantityInStock) ?? 0
            }).ToListAsync();

        ViewData["Title"] = "Vendors";
        ViewData["Subtitle"] = "Who supplies the modems and routers.";
        return View(rows);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "New vendor";
        return View("Form", new AdmVendorForm());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdmVendorForm vm)
    {
        await ValidateAsync(vm);
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "New vendor";
            return View("Form", vm);
        }

        var v = new Vendor();
        Apply(v, vm);
        Db.Set<Vendor>().Add(v);
        await Db.SaveChangesAsync();
        Audit.Record("Vendor.Created", "Vendor", v.VendorId.ToString(), v.Name);
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Added vendor {v.Name}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var v = await Db.Set<Vendor>().AsNoTracking().FirstOrDefaultAsync(x => x.VendorId == id);
        if (v is null) return NotFound();

        var vm = new AdmVendorForm
        {
            VendorId = v.VendorId, Name = v.Name, ContactPerson = v.ContactPerson,
            Phone = v.Phone, Email = v.Email, Address = v.Address
        };
        ViewData["Title"] = "Edit " + v.Name;
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdmVendorForm vm)
    {
        var v = await Db.Set<Vendor>().FirstOrDefaultAsync(x => x.VendorId == vm.VendorId);
        if (v is null) return NotFound();

        await ValidateAsync(vm);
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "Edit " + v.Name;
            return View("Form", vm);
        }

        Apply(v, vm);
        Audit.Record("Vendor.Edited", "Vendor", v.VendorId.ToString(), v.Name);
        await Db.SaveChangesAsync();

        TempData["Flash"] = "Saved " + v.Name + ".";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var v = await Db.Set<Vendor>().FirstOrDefaultAsync(x => x.VendorId == id);
        if (v is null) return NotFound();

        if (await Db.Set<Equipment>().AnyAsync(e => e.VendorId == id))
        {
            TempData["FlashError"] = $"{v.Name} still supplies equipment items, so it cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        Db.Set<Vendor>().Remove(v);
        Audit.Record("Vendor.Deleted", "Vendor", id.ToString(), v.Name);
        await Db.SaveChangesAsync();
        TempData["Flash"] = $"Deleted vendor {v.Name}.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(AdmVendorForm vm)
    {
        var name = (vm.Name ?? "").Trim();
        if (await Db.Set<Vendor>().AnyAsync(v => v.Name == name && v.VendorId != vm.VendorId))
            ModelState.AddModelError(nameof(vm.Name), "A vendor with this name already exists.");
    }

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static void Apply(Vendor v, AdmVendorForm vm)
    {
        v.Name = vm.Name.Trim();
        v.ContactPerson = Blank(vm.ContactPerson);
        v.Phone = Blank(vm.Phone);
        v.Email = Blank(vm.Email);
        v.Address = Blank(vm.Address);
    }
}
