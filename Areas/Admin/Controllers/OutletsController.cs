using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>Sales outlets. Retail employees work at one; orders placed at the counter belong to one.</summary>
public class OutletsController : AdminBaseController
{
    public OutletsController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index()
    {
        var rows = await Db.Set<Outlet>().AsNoTracking().OrderBy(o => o.Name)
            .Select(o => new AdmOutletRow
            {
                OutletId = o.OutletId, Name = o.Name, Address = o.Address, Phone = o.Phone,
                City = Db.Cities.Where(c => c.CityId == o.CityId).Select(c => c.CityName).FirstOrDefault() ?? "",
                Employees = Db.Set<Employee>().Count(e => e.OutletId == o.OutletId),
                Orders = Db.Orders.Count(x => x.OutletId == o.OutletId)
            }).ToListAsync();

        ViewData["Title"] = "Outlets";
        ViewData["Subtitle"] = "Counters where staff place orders and collect deposits.";
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new AdmOutletForm { Cities = await CityListAsync() };
        ViewData["Title"] = "New outlet";
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdmOutletForm vm)
    {
        await ValidateAsync(vm);
        if (!ModelState.IsValid)
        {
            vm.Cities = await CityListAsync();
            ViewData["Title"] = "New outlet";
            return View("Form", vm);
        }

        var outlet = new Outlet
        {
            Name = vm.Name.Trim(), Address = vm.Address.Trim(), CityId = vm.CityId,
            Phone = string.IsNullOrWhiteSpace(vm.Phone) ? null : vm.Phone.Trim()
        };
        Db.Set<Outlet>().Add(outlet);
        await Db.SaveChangesAsync();
        Audit.Record("Outlet.Created", "Outlet", outlet.OutletId.ToString(), outlet.Name);
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Added outlet {outlet.Name}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var o = await Db.Set<Outlet>().AsNoTracking().FirstOrDefaultAsync(x => x.OutletId == id);
        if (o is null) return NotFound();

        var vm = new AdmOutletForm
        {
            OutletId = o.OutletId, Name = o.Name, Address = o.Address, CityId = o.CityId, Phone = o.Phone,
            Cities = await CityListAsync()
        };
        ViewData["Title"] = "Edit " + o.Name;
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdmOutletForm vm)
    {
        var o = await Db.Set<Outlet>().FirstOrDefaultAsync(x => x.OutletId == vm.OutletId);
        if (o is null) return NotFound();

        await ValidateAsync(vm);
        if (!ModelState.IsValid)
        {
            vm.Cities = await CityListAsync();
            ViewData["Title"] = "Edit " + o.Name;
            return View("Form", vm);
        }

        o.Name = vm.Name.Trim();
        o.Address = vm.Address.Trim();
        o.CityId = vm.CityId;
        o.Phone = string.IsNullOrWhiteSpace(vm.Phone) ? null : vm.Phone.Trim();
        Audit.Record("Outlet.Edited", "Outlet", o.OutletId.ToString(), o.Name);
        await Db.SaveChangesAsync();

        TempData["Flash"] = "Saved " + o.Name + ".";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var o = await Db.Set<Outlet>().FirstOrDefaultAsync(x => x.OutletId == id);
        if (o is null) return NotFound();

        if (await Db.Set<Employee>().AnyAsync(e => e.OutletId == id) || await Db.Orders.AnyAsync(x => x.OutletId == id))
        {
            TempData["FlashError"] = $"{o.Name} has employees or orders, so it cannot be deleted. Move the staff first.";
            return RedirectToAction(nameof(Index));
        }

        Db.Set<Outlet>().Remove(o);
        Audit.Record("Outlet.Deleted", "Outlet", id.ToString(), o.Name);
        await Db.SaveChangesAsync();
        TempData["Flash"] = $"Deleted outlet {o.Name}.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(AdmOutletForm vm)
    {
        var name = (vm.Name ?? "").Trim();
        if (await Db.Set<Outlet>().AnyAsync(o => o.Name == name && o.OutletId != vm.OutletId))
            ModelState.AddModelError(nameof(vm.Name), "An outlet with this name already exists.");
        if (vm.CityId > 0 && !await Db.Cities.AnyAsync(c => c.CityId == vm.CityId))
            ModelState.AddModelError(nameof(vm.CityId), "Choose a city from the list.");
    }

    private async Task<List<SelectListItem>> CityListAsync() =>
        (await Db.Cities.AsNoTracking().OrderBy(c => c.CityName).ToListAsync())
            .Select(c => new SelectListItem(c.CityName, c.CityId.ToString())).ToList();
}
