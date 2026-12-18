using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Technical.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Technical.Controllers;

/// <summary>
/// Base for every controller in the Technical area.
/// - The two attributes lock the whole area to the TechnicalStaff role.
/// - It finds (or creates) the Employees row of the signed-in technician once per request.
/// - It holds the helpers several controllers need: history rows, order list rows, technician list.
/// </summary>
[Area("Technical")]
[Authorize(Roles = RoleNames.Technical)]
public abstract class TechnicalBaseController : Controller
{
    protected readonly NexusDbContext Db;
    protected readonly AuditService Audit;

    protected TechStaff Staff { get; private set; } = new(0, "");

    protected TechnicalBaseController(NexusDbContext db, AuditService audit)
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
        await next();
    }

    private async Task<TechStaff> LoadStaffAsync()
    {
        var uid = CurrentUserId;
        var emp = await Db.Set<Employee>().Where(e => e.UserId == uid).FirstOrDefaultAsync();

        if (emp is null)
        {
            emp = new Employee
            {
                UserId = uid,
                FullName = User.Identity?.Name ?? "Technician",
                Designation = "Field Technician"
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
        return new TechStaff(emp.EmployeeId, emp.FullName);
    }

    /// <summary>The current time in Pakistan. Installation visits are booked in local time.</summary>
    protected static DateTime LocalNow()
    {
        foreach (var id in new[] { "Pakistan Standard Time", "Asia/Karachi" })
        {
            try { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(id)); }
            catch (TimeZoneNotFoundException) { }
        }
        return DateTime.UtcNow;
    }

    /// <summary>Adds one row to the order's status history. The caller saves.</summary>
    protected void AddHistory(string orderId, OrderStatus? from, OrderStatus to, string? remarks) =>
        Db.Set<OrderStatusHistory>().Add(new OrderStatusHistory
        {
            OrderId = orderId,
            OldStatus = from?.ToString(),
            NewStatus = to.ToString(),
            ChangedByUserId = CurrentUserId,
            ChangedAt = DateTime.UtcNow,
            Remarks = remarks
        });

    /// <summary>Employees whose account has the TechnicalStaff role, for the technician drop-down.</summary>
    protected async Task<List<SelectListItem>> TechniciansAsync()
    {
        var people = await Db.Set<Employee>().AsNoTracking()
            .Where(e => Db.Users.Any(u => u.UserId == e.UserId && u.Role.RoleName == RoleNames.Technical))
            .OrderBy(e => e.FullName)
            .Select(e => new { e.EmployeeId, e.FullName })
            .ToListAsync();
        return people.Select(p => new SelectListItem(p.FullName, p.EmployeeId.ToString())).ToList();
    }

    /// <summary>Order rows for lists: joins customer, city, type, plan and the booked technician.</summary>
    protected IQueryable<TechOrderRow> ToRows(IQueryable<Order> orders) =>
        orders.Select(o => new TechOrderRow
        {
            OrderId = o.OrderId,
            CustomerName = o.Customer.FullName,
            Phone = o.Customer.Phone,
            City = o.Customer.City.CityName,
            TypeName = o.ConnectionType.Name,
            PlanName = o.Plan.PlanName,
            Connections = o.NumberOfConnections,
            Status = o.Status,
            OrderDate = o.OrderDate,
            ScheduledDate = o.ScheduledDate,
            Technician = Db.Set<Employee>()
                .Where(e => e.EmployeeId == o.TechnicianId)
                .Select(e => e.FullName).FirstOrDefault()
        });

    /// <summary>Connection rows with plan, city and equipment looked up without relying on navigation names.</summary>
    protected IQueryable<TechConnectionRow> ToConnectionRows(IQueryable<Connection> connections) =>
        connections.Select(c => new TechConnectionRow
        {
            AccountId = c.AccountId,
            OrderId = c.OrderId,
            CustomerName = c.Customer.FullName,
            PlanName = c.Plan.PlanName,
            City = Db.Cities.Where(x => x.CityId == c.CityId).Select(x => x.CityName).FirstOrDefault() ?? "",
            Equipment = Db.Set<Equipment>().Where(e => e.EquipmentId == c.EquipmentId)
                .Select(e => e.Model).FirstOrDefault(),
            Status = c.Status,
            ActivatedAt = c.ActivatedAt,
            DeactivatedAt = c.DeactivatedAt
        });
}
