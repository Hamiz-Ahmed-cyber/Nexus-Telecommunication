using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;
using UserEntity = Nexus.Models.User;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>
/// Staff members. One employee = one Users row (sign-in) + one Employees row (name, phone, outlet).
/// Both are created together in a transaction. Employees are never deleted, because orders, feasibility
/// checks and payments point at them; they are suspended instead.
/// </summary>
public class EmployeesController : AdminBaseController
{
    private const int PageSize = 15;
    private readonly PasswordHasher<UserEntity> _hasher = new();

    public EmployeesController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ----------------------------------------------------------------- list
    public async Task<IActionResult> Index(string? q, string? role, int? outletId, string? status, int page = 1)
    {
        var query = Db.Set<Employee>().AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(e => e.FullName.Contains(term) || e.User.Username.Contains(term) || e.User.Email.Contains(term));
        }
        if (!string.IsNullOrEmpty(role)) query = query.Where(e => e.User.Role.RoleName == role);
        if (outletId is int oid) query = query.Where(e => e.OutletId == oid);
        if (status == "active") query = query.Where(e => e.User.IsActive == true);
        if (status == "suspended") query = query.Where(e => e.User.IsActive == false);

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await query.OrderBy(e => e.FullName)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(e => new AdmEmployeeRow
            {
                EmployeeId = e.EmployeeId,
                UserId = e.UserId,
                FullName = e.FullName,
                Username = e.User.Username,
                Email = e.User.Email,
                Role = e.User.Role.RoleName,
                Designation = e.Designation,
                Phone = e.Phone,
                Outlet = e.Outlet == null ? null : e.Outlet.Name,
                IsActive = e.User.IsActive == true
            }).ToListAsync();

        var vm = new AdmEmployeeListVm
        {
            Rows = rows,
            Q = q,
            Role = role,
            OutletId = outletId,
            Status = status,
            Roles = await StaffRolesAsync(useName: true),
            Outlets = await OutletListAsync(),
            Pager = new PagerVm
            {
                Page = page,
                PageSize = PageSize,
                Total = total,
                Controller = "Employees",
                Query = new Dictionary<string, string?>
                {
                    ["q"] = q,
                    ["role"] = role,
                    ["outletId"] = outletId?.ToString(),
                    ["status"] = status
                }
            }
        };
        ViewData["Title"] = "Employees";
        ViewData["Subtitle"] = "Retail, technical and accounts staff.";
        return View(vm);
    }

    // -------------------------------------------------------------- details
    public async Task<IActionResult> Details(int id)
    {
        var row = await Db.Set<Employee>().AsNoTracking().Where(e => e.EmployeeId == id)
            .Select(e => new AdmEmployeeRow
            {
                EmployeeId = e.EmployeeId,
                UserId = e.UserId,
                FullName = e.FullName,
                Username = e.User.Username,
                Email = e.User.Email,
                Role = e.User.Role.RoleName,
                Designation = e.Designation,
                Phone = e.Phone,
                Outlet = e.Outlet == null ? null : e.Outlet.Name,
                IsActive = e.User.IsActive == true
            }).FirstOrDefaultAsync();
        if (row is null) return NotFound();

        var userId = row.UserId;
        var key = userId.ToString();

        var vm = new AdmEmployeeDetailsVm
        {
            Row = row,
            OrdersPlaced = await Db.Orders.CountAsync(o => o.PlacedByEmployeeId == id),
            ChecksDone = await Db.Set<FeasibilityCheck>().CountAsync(f => f.TechnicianId == id),
            PaymentsReceived = await Db.Set<Payment>().CountAsync(p => p.ReceivedByUserId == userId),
            AmountReceived = await Db.Set<Payment>().Where(p => p.ReceivedByUserId == userId).SumAsync(p => (decimal?)p.Amount) ?? 0m,
            Activity = await Db.AuditLogs.AsNoTracking()
                .Where(a => (a.EntityType == "User" && a.EntityId == key)
                         || (a.EntityType == "Employee" && a.EntityId == id.ToString()))
                .OrderByDescending(a => a.CreatedAt).Take(20)
                .Select(a => new AuditRow
                {
                    CreatedAt = a.CreatedAt,
                    Username = a.Username,
                    Action = a.Action,
                    EntityType = a.EntityType,
                    EntityId = a.EntityId,
                    Details = a.Details,
                    IpAddress = a.IpAddress
                }).ToListAsync()
        };
        ViewData["Title"] = row.FullName;
        ViewData["Subtitle"] = "Staff profile and what this person has done.";
        return View(vm);
    }

    // --------------------------------------------------------------- create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new AdmEmployeeCreateVm();
        await FillCreateListsAsync(vm);
        ViewData["Title"] = "New employee";
        ViewData["Subtitle"] = "Creates the sign-in and the staff profile together.";
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdmEmployeeCreateVm vm)
    {
        var username = (vm.Username ?? "").Trim();
        var email = (vm.Email ?? "").Trim();

        var role = await Db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.RoleId == vm.RoleId);
        if (role is null || !IsStaffRole(role.RoleName))
            ModelState.AddModelError(nameof(vm.RoleId), "Choose Retail Employee, Technical Staff or Accounts.");
        else if (role.RoleName == RoleNames.Retail && vm.OutletId is null)
            ModelState.AddModelError(nameof(vm.OutletId), "Retail employees must be assigned to an outlet.");

        if (vm.OutletId is int oid && !await Db.Set<Outlet>().AnyAsync(o => o.OutletId == oid))
            ModelState.AddModelError(nameof(vm.OutletId), "Choose an outlet from the list.");
        if (await Db.Users.AnyAsync(u => u.Username == username))
            ModelState.AddModelError(nameof(vm.Username), "That username is taken.");
        if (await Db.Users.AnyAsync(u => u.Email == email))
            ModelState.AddModelError(nameof(vm.Email), "That email is already used.");

        if (!ModelState.IsValid || role is null)
        {
            await FillCreateListsAsync(vm);
            ViewData["Title"] = "New employee";
            return View(vm);
        }

        // Only retail staff have an outlet.
        var outletId = role.RoleName == RoleNames.Retail ? vm.OutletId : null;

        await using var tx = await Db.Database.BeginTransactionAsync();

        var user = new UserEntity { Username = username, Email = email, RoleId = role.RoleId, IsActive = true };
        user.PasswordHash = _hasher.HashPassword(user, vm.Password);
        Db.Users.Add(user);
        await Db.SaveChangesAsync();

        var emp = new Employee
        {
            UserId = user.UserId,
            FullName = vm.FullName.Trim(),
            Phone = string.IsNullOrWhiteSpace(vm.Phone) ? null : vm.Phone.Trim(),
            Designation = string.IsNullOrWhiteSpace(vm.Designation) ? null : vm.Designation.Trim(),
            OutletId = outletId
        };
        Db.Set<Employee>().Add(emp);
        await Db.SaveChangesAsync();

        Audit.Record("Employee.Created", "Employee", emp.EmployeeId.ToString(), $"{emp.FullName} ({username}) as {role.RoleName}");
        await Db.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["Flash"] = $"Added {emp.FullName} as {role.RoleName}.";
        return RedirectToAction(nameof(Details), new { id = emp.EmployeeId });
    }

    // ----------------------------------------------------------------- edit
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var e = await Db.Set<Employee>().AsNoTracking().Include(x => x.User).ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(x => x.EmployeeId == id);
        if (e is null) return NotFound();

        var vm = new AdmEmployeeEditVm
        {
            EmployeeId = e.EmployeeId,
            UserId = e.UserId,
            Username = e.User.Username,
            RoleName = e.User.Role.RoleName,
            IsRetail = e.User.Role.RoleName == RoleNames.Retail,
            FullName = e.FullName,
            Email = e.User.Email,
            Phone = e.Phone,
            Designation = e.Designation,
            OutletId = e.OutletId,
            Outlets = await OutletListAsync()
        };
        ViewData["Title"] = "Edit " + e.FullName;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdmEmployeeEditVm vm)
    {
        var e = await Db.Set<Employee>().Include(x => x.User).ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(x => x.EmployeeId == vm.EmployeeId);
        if (e is null) return NotFound();

        vm.Username = e.User.Username;
        vm.RoleName = e.User.Role.RoleName;
        vm.IsRetail = e.User.Role.RoleName == RoleNames.Retail;

        var email = (vm.Email ?? "").Trim();
        if (await Db.Users.AnyAsync(u => u.Email == email && u.UserId != e.UserId))
            ModelState.AddModelError(nameof(vm.Email), "That email is already used.");
        if (vm.IsRetail && vm.OutletId is null)
            ModelState.AddModelError(nameof(vm.OutletId), "Retail employees must be assigned to an outlet.");
        if (vm.OutletId is int oid && !await Db.Set<Outlet>().AnyAsync(o => o.OutletId == oid))
            ModelState.AddModelError(nameof(vm.OutletId), "Choose an outlet from the list.");

        if (!ModelState.IsValid)
        {
            vm.Outlets = await OutletListAsync();
            ViewData["Title"] = "Edit " + e.FullName;
            return View(vm);
        }

        e.FullName = vm.FullName.Trim();
        e.Phone = string.IsNullOrWhiteSpace(vm.Phone) ? null : vm.Phone.Trim();
        e.Designation = string.IsNullOrWhiteSpace(vm.Designation) ? null : vm.Designation.Trim();
        e.OutletId = vm.IsRetail ? vm.OutletId : null;
        e.User.Email = email;

        Audit.Record("Employee.Edited", "Employee", e.EmployeeId.ToString(), e.FullName);
        await Db.SaveChangesAsync();

        TempData["Flash"] = "Saved " + e.FullName + ".";
        return RedirectToAction(nameof(Details), new { id = e.EmployeeId });
    }

    // ------------------------------------------------- suspend / activate
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, bool activate)
    {
        var e = await Db.Set<Employee>().Include(x => x.User).FirstOrDefaultAsync(x => x.EmployeeId == id);
        if (e is null) return NotFound();

        e.User.IsActive = activate;
        Audit.Record(activate ? "Employee.Activated" : "Employee.Suspended", "Employee", id.ToString(), e.FullName);
        // The User audit row lets the Users > Details page show the same event.
        Audit.Record(activate ? "User.Activated" : "User.Suspended", "User", e.UserId.ToString(), e.User.Username);
        await Db.SaveChangesAsync();

        TempData["Flash"] = activate ? $"{e.FullName} can sign in again." : $"{e.FullName} is suspended and cannot sign in.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // -------------------------------------------------------------- helpers
    private static bool IsStaffRole(string name) =>
        name == RoleNames.Retail || name == RoleNames.Technical || name == RoleNames.Accounts;

    private async Task<List<SelectListItem>> StaffRolesAsync(bool useName)
    {
        var roles = await Db.Roles.AsNoTracking().OrderBy(r => r.RoleId).ToListAsync();
        return roles.Where(r => IsStaffRole(r.RoleName))
            .Select(r => new SelectListItem(r.RoleName, useName ? r.RoleName : r.RoleId.ToString())).ToList();
    }

    private async Task<List<SelectListItem>> OutletListAsync() =>
        (await Db.Set<Outlet>().AsNoTracking().OrderBy(o => o.Name).ToListAsync())
            .Select(o => new SelectListItem(o.Name, o.OutletId.ToString())).ToList();

    private async Task FillCreateListsAsync(AdmEmployeeCreateVm vm)
    {
        vm.Roles = await StaffRolesAsync(useName: false);
        vm.Outlets = await OutletListAsync();
    }
}