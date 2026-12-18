using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Retail.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Retail.Controllers;

/// <summary>
/// Base for every controller in the Retail area.
/// - Locks the area to the RetailEmployee role.
/// - Finds the signed-in employee's profile and outlet once per request.
///   If a retail user has no Employees row yet, one is created (and the outlet is assigned
///   when there is only one outlet), so a new account never lands on an error page.
/// </summary>
[Area("Retail")]
[Authorize(Roles = RoleNames.Retail)]
public abstract class RetailBaseController : Controller
{
    protected readonly NexusDbContext Db;
    protected readonly AuditService Audit;

    protected StaffInfo Staff { get; private set; } = new(0, "", null, null);

    protected RetailBaseController(NexusDbContext db, AuditService audit)
    {
        Db = db;
        Audit = audit;
    }

    protected int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Staff = await LoadStaffAsync();
        ViewData["StaffName"] = Staff.FullName;
        ViewData["OutletName"] = Staff.OutletName;
        await next();
    }

    private async Task<StaffInfo> LoadStaffAsync()
    {
        var uid = CurrentUserId;
        var emp = await Db.Set<Employee>().Where(e => e.UserId == uid).FirstOrDefaultAsync();

        if (emp is null)
        {
            emp = new Employee
            {
                UserId = uid,
                FullName = User.Identity?.Name ?? "Retail employee",
                Designation = "Retail Employee"
            };
            Db.Set<Employee>().Add(emp);
            try
            {
                await Db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Two requests raced to create the row (UserId is unique). Use the winner's row.
                Db.Entry(emp).State = EntityState.Detached;
                emp = await Db.Set<Employee>().FirstAsync(e => e.UserId == uid);
            }
        }

        if (emp.OutletId is null)
        {
            var outletIds = await Db.Set<Outlet>().Select(o => o.OutletId).Take(2).ToListAsync();
            if (outletIds.Count == 1)
            {
                emp.OutletId = outletIds[0];
                await Db.SaveChangesAsync();
            }
        }

        string? outletName = null;
        if (emp.OutletId is int oid)
            outletName = await Db.Set<Outlet>().Where(o => o.OutletId == oid).Select(o => o.Name).FirstOrDefaultAsync();

        return new StaffInfo(emp.EmployeeId, emp.FullName, emp.OutletId, outletName);
    }

    /// <summary>Start of "today" for the counter (Pakistan time), as a UTC instant, because the database stores UTC.</summary>
    protected static DateTime TodayStartUtc()
    {
        TimeZoneInfo? tz = null;
        foreach (var id in new[] { "Pakistan Standard Time", "Asia/Karachi" })
        {
            try { tz = TimeZoneInfo.FindSystemTimeZoneById(id); break; } catch (TimeZoneNotFoundException) { }
        }
        if (tz is null) return DateTime.UtcNow.Date;
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        return TimeZoneInfo.ConvertTimeToUtc(localNow.Date, tz);
    }

    /// <summary>Order rows for lists: joins customer, type and plan, and sums the deposit already collected.</summary>
    protected IQueryable<RetailOrderRow> ToRows(IQueryable<Order> orders) =>
        orders.Select(o => new RetailOrderRow
        {
            OrderId = o.OrderId,
            CustomerName = o.Customer.FullName,
            Phone = o.Customer.Phone,
            TypeName = o.ConnectionType.Name,
            PlanName = o.Plan.PlanName,
            Connections = o.NumberOfConnections,
            Payable = o.DepositPayable,
            Paid = Db.Set<Payment>()
                .Where(p => p.OrderId == o.OrderId && p.PaymentType == "SecurityDeposit")
                .Sum(p => (decimal?)p.Amount) ?? 0m,
            Status = o.Status,
            OrderDate = o.OrderDate,
            Online = o.OutletId == null
        });
}
