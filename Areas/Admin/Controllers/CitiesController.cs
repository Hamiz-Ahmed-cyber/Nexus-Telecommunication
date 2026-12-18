using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>
/// Cities and their 3-digit codes. The code becomes part of every Account ID
/// (letter + city code + serial), so it is locked once a connection uses it.
/// </summary>
public class CitiesController : AdminBaseController
{
    public CitiesController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index()
    {
        var rows = await Db.Cities.AsNoTracking().OrderBy(c => c.CityName)
            .Select(c => new AdmCityRow
            {
                CityId = c.CityId,
                Name = c.CityName,
                Code = c.CityCode,
                Customers = Db.Customers.Count(x => x.CityId == c.CityId),
                Outlets = Db.Set<Outlet>().Count(o => o.CityId == c.CityId),
                Connections = Db.Set<Connection>().Count(x => x.CityId == c.CityId)
            }).ToListAsync();

        ViewData["Title"] = "Cities";
        ViewData["Subtitle"] = "Where Nexus works. The code is used inside Account IDs.";
        return View(rows);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "New city";
        return View("Form", new AdmCityForm());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdmCityForm vm)
    {
        var name = (vm.Name ?? "").Trim();
        var code = (vm.Code ?? "").Trim();
        await CheckUniqueAsync(vm, name, code);

        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "New city";
            return View("Form", vm);
        }

        var city = new City { CityName = name, CityCode = code };
        Db.Cities.Add(city);
        await Db.SaveChangesAsync();                       // need the new id for the audit row
        Audit.Record("City.Created", "City", city.CityId.ToString(), $"{name} ({code})");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Added {name}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await Db.Cities.AsNoTracking().FirstOrDefaultAsync(x => x.CityId == id);
        if (c is null) return NotFound();

        var vm = new AdmCityForm
        {
            CityId = c.CityId, Name = c.CityName, Code = c.CityCode,
            CodeLocked = await Db.Set<Connection>().AnyAsync(x => x.CityId == id)
        };
        ViewData["Title"] = "Edit " + c.CityName;
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdmCityForm vm)
    {
        var city = await Db.Cities.FirstOrDefaultAsync(x => x.CityId == vm.CityId);
        if (city is null) return NotFound();

        vm.CodeLocked = await Db.Set<Connection>().AnyAsync(x => x.CityId == vm.CityId);
        var name = (vm.Name ?? "").Trim();
        var code = vm.CodeLocked ? city.CityCode : (vm.Code ?? "").Trim();   // a locked code cannot change
        if (vm.CodeLocked) { vm.Code = code; ModelState.Remove(nameof(vm.Code)); }
        await CheckUniqueAsync(vm, name, code);

        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "Edit " + city.CityName;
            return View("Form", vm);
        }

        var changes = new List<string>();
        if (city.CityName != name) { changes.Add($"name {city.CityName} -> {name}"); city.CityName = name; }
        if (city.CityCode != code) { changes.Add($"code {city.CityCode} -> {code}"); city.CityCode = code; }
        if (changes.Count > 0) Audit.Record("City.Edited", "City", city.CityId.ToString(), string.Join("; ", changes));
        await Db.SaveChangesAsync();

        TempData["Flash"] = "Saved " + name + ".";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var city = await Db.Cities.FirstOrDefaultAsync(x => x.CityId == id);
        if (city is null) return NotFound();

        var inUse = await Db.Customers.AnyAsync(x => x.CityId == id)
            || await Db.Set<Outlet>().AnyAsync(o => o.CityId == id)
            || await Db.Set<Connection>().AnyAsync(x => x.CityId == id);
        if (inUse)
        {
            TempData["FlashError"] = $"{city.CityName} is used by customers, outlets or connections, so it cannot be deleted.";
            return RedirectToAction(nameof(Index));
        }

        Db.Cities.Remove(city);
        Audit.Record("City.Deleted", "City", id.ToString(), $"{city.CityName} ({city.CityCode})");
        await Db.SaveChangesAsync();
        TempData["Flash"] = $"Deleted {city.CityName}.";
        return RedirectToAction(nameof(Index));
    }

    private async Task CheckUniqueAsync(AdmCityForm vm, string name, string code)
    {
        if (await Db.Cities.AnyAsync(c => c.CityName == name && c.CityId != vm.CityId))
            ModelState.AddModelError(nameof(vm.Name), "A city with this name already exists.");
        if (await Db.Cities.AnyAsync(c => c.CityCode == code && c.CityId != vm.CityId))
            ModelState.AddModelError(nameof(vm.Code), "Another city already uses this code.");
    }
}
