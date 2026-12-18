using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Customer.ViewModels;
using Nexus.Data;

namespace Nexus.Areas.Customer.Controllers;

public class ProfileController : CustomerBaseController
{
    public ProfileController(NexusDbContext db) : base(db) { }

    // GET: /Customer/Profile
    public async Task<IActionResult> Index()
    {
        var customer = await Db.Customers
            .Include(c => c.City)
            .Include(c => c.User)
            .FirstOrDefaultAsync(c => c.CustomerId == CurrentCustomer.CustomerId);

        if (customer == null) return NotFound();

        var activeConnections = await Db.Connections.CountAsync(c => c.CustomerId == customer.CustomerId && c.Status == Models.ConnectionStatus.Active);
        var totalOrders = await Db.Orders.CountAsync(o => o.CustomerId == customer.CustomerId);

        var vm = new ProfileVm
        {
            CustomerId = customer.CustomerId,
            Username = customer.User?.Username ?? "N/A",
            FullName = customer.FullName,
            Email = customer.Email ?? customer.User?.Email ?? "",
            Phone = customer.Phone,
            Address = customer.Address,
            CityId = customer.CityId,
            CityName = customer.City?.CityName ?? "",
            CustomerType = customer.CustomerType,
            CompanyName = customer.CompanyName,
            MemberSince = customer.CreatedAt,
            ActiveConnectionsCount = activeConnections,
            TotalOrdersCount = totalOrders,
            Cities = await GetCitiesListAsync()
        };

        return View(vm);
    }

    // POST: /Customer/Profile
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileVm vm)
    {
        vm.Cities = await GetCitiesListAsync();

        if (string.Equals(vm.CustomerType, "Corporate", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(vm.CompanyName))
        {
            ModelState.AddModelError(nameof(vm.CompanyName), "Company Name is required for corporate accounts.");
        }

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        var customer = await Db.Customers
            .Include(c => c.User)
            .FirstOrDefaultAsync(c => c.CustomerId == CurrentCustomer.CustomerId);

        if (customer == null) return NotFound();

        // Update customer profile
        customer.FullName = vm.FullName.Trim();
        customer.Email = vm.Email.Trim();
        customer.Phone = vm.Phone.Trim();
        customer.Address = vm.Address.Trim();
        customer.CityId = vm.CityId;
        customer.CustomerType = vm.CustomerType;
        customer.CompanyName = string.Equals(vm.CustomerType, "Corporate", StringComparison.OrdinalIgnoreCase)
            ? vm.CompanyName?.Trim()
            : null;

        // Keep User Email in sync
        if (customer.User != null)
        {
            customer.User.Email = vm.Email.Trim();
        }

        await Db.SaveChangesAsync();

        TempData["ProfileSuccess"] = "Your profile details have been successfully updated.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<List<SelectListItem>> GetCitiesListAsync()
    {
        return await Db.Cities
            .OrderBy(c => c.CityName)
            .Select(c => new SelectListItem
            {
                Value = c.CityId.ToString(),
                Text = $"{c.CityName} ({c.CityCode.Trim()})"
            })
            .ToListAsync();
    }
}
