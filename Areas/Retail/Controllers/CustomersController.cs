using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Areas.Retail.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

// The area "Customer" is a namespace (Nexus.Areas.Customer), so the plain name Customer would
// point at it. This alias names the database entity unambiguously.
using CustomerEntity = Nexus.Models.Customer;

namespace Nexus.Areas.Retail.Controllers;

public class CustomersController : RetailBaseController
{
    private const int PageSize = 15;

    public CustomersController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ---------------------------------------------------------------- list
    public async Task<IActionResult> Index(string? q, string? type, int page = 1)
    {
        var query = Db.Customers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.FullName.Contains(term) || c.Phone.Contains(term)
                || (c.Email != null && c.Email.Contains(term))
                || (c.CompanyName != null && c.CompanyName.Contains(term)));
        }
        if (type == "Individual" || type == "Corporate") query = query.Where(c => c.CustomerType == type);

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await query.OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(c => new CustomerRow
            {
                CustomerId = c.CustomerId,
                FullName = c.FullName,
                CustomerType = c.CustomerType,
                CompanyName = c.CompanyName,
                Phone = c.Phone,
                Email = c.Email,
                City = c.City.CityName,
                HasLogin = c.UserId != null,
                OrderCount = Db.Orders.Count(o => o.CustomerId == c.CustomerId),
                CreatedAt = c.CreatedAt
            }).ToListAsync();

        var vm = new CustomerListVm
        {
            Rows = rows, Q = q, Type = type,
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Customers",
                Query = new Dictionary<string, string?> { ["q"] = q, ["type"] = type }
            }
        };
        ViewData["Title"] = "Customers";
        ViewData["Subtitle"] = "Find a customer or register a walk-in.";
        return View(vm);
    }

    // ------------------------------------------------------------- details
    public async Task<IActionResult> Details(int id)
    {
        var vm = await Db.Customers.AsNoTracking().Where(c => c.CustomerId == id)
            .Select(c => new CustomerDetailsVm
            {
                CustomerId = c.CustomerId, FullName = c.FullName, CustomerType = c.CustomerType,
                CompanyName = c.CompanyName, Email = c.Email, Phone = c.Phone, Address = c.Address,
                City = c.City.CityName, HasLogin = c.UserId != null, CreatedAt = c.CreatedAt
            }).FirstOrDefaultAsync();
        if (vm is null) return NotFound();

        vm.Orders = await ToRows(Db.Orders.AsNoTracking().Where(o => o.CustomerId == id))
            .OrderByDescending(r => r.OrderDate).Take(15).ToListAsync();

        var conns = await Db.Set<Connection>().AsNoTracking().Where(c => c.CustomerId == id)
            .OrderByDescending(c => c.ActivatedAt)
            .Select(c => new { c.AccountId, Plan = c.Plan.PlanName, c.Status, c.ActivatedAt })
            .ToListAsync();
        vm.Connections = conns.Select(c => new CustomerConnectionRow(c.AccountId, c.Plan, c.Status.ToString(), c.ActivatedAt)).ToList();

        ViewData["Title"] = vm.FullName;
        ViewData["Subtitle"] = "Profile, orders and connections.";
        return View(vm);
    }

    // -------------------------------------------------------------- create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new CustomerFormVm { Cities = await CitiesAsync() };
        SetFormTitles(isNew: true);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CustomerFormVm vm)
    {
        Normalise(vm);
        ValidateCorporate(vm);

        // A family or office can share a phone, so a repeat is a warning the employee can override.
        if (!vm.AllowDuplicatePhone && ModelState.IsValid)
        {
            var phone = vm.Phone;
            var dup = await Db.Customers.AsNoTracking().Where(c => c.Phone == phone)
                .Select(c => c.FullName).FirstOrDefaultAsync();
            if (dup is not null)
            {
                vm.DuplicateOf = dup;
                ModelState.AddModelError(nameof(vm.Phone), $"This phone number already belongs to {dup}.");
            }
        }

        if (!ModelState.IsValid)
        {
            vm.Cities = await CitiesAsync();
            SetFormTitles(isNew: true);
            return View(vm);
        }

        var entity = new CustomerEntity
        {
            FullName = vm.FullName,
            CustomerType = vm.CustomerType,
            CompanyName = vm.CustomerType == "Corporate" ? vm.CompanyName : null,
            Email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email,
            Phone = vm.Phone,
            Address = vm.Address,
            CityId = vm.CityId!.Value,
            CreatedAt = DateTime.UtcNow
        };
        Db.Customers.Add(entity);
        await Db.SaveChangesAsync();

        Audit.Record("Customer.Created", "Customer", entity.CustomerId.ToString(),
            $"{entity.FullName} ({entity.CustomerType}) at outlet {Staff.OutletName ?? "none"}");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Registered {entity.FullName}.";
        return vm.PlaceOrderNext
            ? RedirectToAction("Create", "Orders", new { customerId = entity.CustomerId })
            : RedirectToAction(nameof(Details), new { id = entity.CustomerId });
    }

    // ---------------------------------------------------------------- edit
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var vm = await Db.Customers.AsNoTracking().Where(c => c.CustomerId == id)
            .Select(c => new CustomerFormVm
            {
                CustomerId = c.CustomerId, FullName = c.FullName, CustomerType = c.CustomerType,
                CompanyName = c.CompanyName, Email = c.Email, Phone = c.Phone, Address = c.Address,
                CityId = c.CityId
            }).FirstOrDefaultAsync();
        if (vm is null) return NotFound();

        vm.Cities = await CitiesAsync();
        SetFormTitles(isNew: false, name: vm.FullName);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CustomerFormVm vm)
    {
        Normalise(vm);
        ValidateCorporate(vm);

        // Load the real row and change only the form's fields. UserId (the portal login link)
        // and CreatedAt are never touched.
        var entity = await Db.Customers.FirstOrDefaultAsync(c => c.CustomerId == vm.CustomerId);
        if (entity is null) return NotFound();

        if (!ModelState.IsValid)
        {
            vm.Cities = await CitiesAsync();
            SetFormTitles(isNew: false, name: entity.FullName);
            return View(vm);
        }

        entity.FullName = vm.FullName;
        entity.CustomerType = vm.CustomerType;
        entity.CompanyName = vm.CustomerType == "Corporate" ? vm.CompanyName : null;
        entity.Email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email;
        entity.Phone = vm.Phone;
        entity.Address = vm.Address;
        entity.CityId = vm.CityId!.Value;

        Audit.Record("Customer.Edited", "Customer", entity.CustomerId.ToString(), entity.FullName);
        await Db.SaveChangesAsync();

        TempData["Flash"] = "Customer details saved.";
        return RedirectToAction(nameof(Details), new { id = entity.CustomerId });
    }

    // ------------------------------------------------------------- helpers
    private void ValidateCorporate(CustomerFormVm vm)
    {
        if (vm.CustomerType != "Individual" && vm.CustomerType != "Corporate")
            ModelState.AddModelError(nameof(vm.CustomerType), "Choose Individual or Corporate.");
        if (vm.CustomerType == "Corporate" && string.IsNullOrWhiteSpace(vm.CompanyName))
            ModelState.AddModelError(nameof(vm.CompanyName), "Enter the company name for a corporate customer.");
    }

    private static void Normalise(CustomerFormVm vm)
    {
        vm.FullName = (vm.FullName ?? "").Trim();
        vm.Phone = (vm.Phone ?? "").Trim();
        vm.Address = (vm.Address ?? "").Trim();
        vm.Email = vm.Email?.Trim();
        vm.CompanyName = vm.CompanyName?.Trim();
    }

    private async Task<List<SelectListItem>> CitiesAsync()
    {
        var cities = await Db.Cities.AsNoTracking().OrderBy(c => c.CityName)
            .Select(c => new { c.CityId, c.CityName }).ToListAsync();
        return cities.Select(c => new SelectListItem(c.CityName, c.CityId.ToString())).ToList();
    }

    private void SetFormTitles(bool isNew, string? name = null)
    {
        ViewData["Title"] = isNew ? "Register customer" : "Edit " + name;
        ViewData["Subtitle"] = isNew ? "A walk-in customer, no portal login needed." : "Update contact details.";
    }
}
