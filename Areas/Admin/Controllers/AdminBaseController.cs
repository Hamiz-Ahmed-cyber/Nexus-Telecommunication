using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>
/// Every controller in the Admin area inherits this class.
/// The two attributes lock the WHOLE area: no sign-in goes to the login page,
/// a signed-in non-admin sees Access Denied.
/// </summary>
[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public abstract class AdminBaseController : Controller
{
    protected readonly NexusDbContext Db;
    protected readonly AuditService Audit;

    protected AdminBaseController(NexusDbContext db, AuditService audit)
    {
        Db = db;
        Audit = audit;
    }

    protected int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        ViewData["AdminName"] = User.Identity?.Name ?? "Admin";
        base.OnActionExecuting(context);
    }
}
