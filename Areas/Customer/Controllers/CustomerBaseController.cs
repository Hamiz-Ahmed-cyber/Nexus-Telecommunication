using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Areas.Customer.Controllers;

// The area is named "Customer", which clashes with the Nexus.Models.Customer entity
// inside this namespace. This alias avoids the clash everywhere in the area.
using CustomerEntity = Nexus.Models.Customer;

/// <summary>
/// Base class for every controller in the Customer area.
/// - Locks the area to the Customer role.
/// - Loads the signed-in customer once per request and feeds the layout (name, initials).
/// </summary>
[Area("Customer")]
[Authorize(Roles = RoleNames.Customer)]
public abstract class CustomerBaseController : Controller
{
    protected readonly NexusDbContext Db;
    protected CustomerBaseController(NexusDbContext db) => Db = db;

    protected CustomerEntity CurrentCustomer { get; private set; } = null!;

    protected int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var customer = await Db.Customers.AsNoTracking().Include(c => c.City)
            .FirstOrDefaultAsync(c => c.UserId == CurrentUserId);

        if (customer is null)
        {
            // A Customer-role login with no Customers row: send back to sign-in rather than crash.
            context.Result = RedirectToAction("Login", "Account", new { area = "" });
            return;
        }

        CurrentCustomer = customer;
        ViewData["CustomerName"] = customer.FullName;
        ViewData["CustomerInitials"] = Initials(customer.FullName);
        await next();
    }

    private static string Initials(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "C",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant()
        };
    }
}
