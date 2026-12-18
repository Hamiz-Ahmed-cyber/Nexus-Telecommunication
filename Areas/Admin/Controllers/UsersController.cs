using System.Security.Cryptography;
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

public class UsersController : AdminBaseController
{
    private const int PageSize = 15;
    private readonly PasswordHasher<UserEntity> _hasher = new();

    public UsersController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ---------------------------------------------------------------- list
    public async Task<IActionResult> Index(string? q, string? role, string? status,
        string sort = "created", bool desc = true, int page = 1)
    {
        var query = Db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(u => u.Username.Contains(term) || u.Email.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(role)) query = query.Where(u => u.Role.RoleName == role);
        if (status == "active") query = query.Where(u => u.IsActive == true);
        if (status == "suspended") query = query.Where(u => u.IsActive == false);

        var total = await query.CountAsync();

        IOrderedQueryable<UserEntity> ordered = sort switch
        {
            "username" => desc ? query.OrderByDescending(u => u.Username) : query.OrderBy(u => u.Username),
            "email" => desc ? query.OrderByDescending(u => u.Email) : query.OrderBy(u => u.Email),
            "role" => desc ? query.OrderByDescending(u => u.Role.RoleName) : query.OrderBy(u => u.Role.RoleName),
            "id" => desc ? query.OrderByDescending(u => u.UserId) : query.OrderBy(u => u.UserId),
            _ => desc ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt)
        };

        page = Math.Max(1, page);
        var rows = await ordered.Skip((page - 1) * PageSize).Take(PageSize)
            .Select(u => new UserRow
            {
                UserId = u.UserId,
                Username = u.Username,
                Email = u.Email,
                Role = u.Role.RoleName,
                IsActive = u.IsActive == true,
                CreatedAt = u.CreatedAt
            }).ToListAsync();

        var vm = new UserListVm
        {
            Rows = rows, Q = q, Role = role, Status = status, Sort = sort, Desc = desc,
            Roles = await RoleListAsync(includeCustomer: true),
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Users",
                Query = new Dictionary<string, string?>
                {
                    ["q"] = q, ["role"] = role, ["status"] = status, ["sort"] = sort, ["desc"] = desc.ToString().ToLowerInvariant()
                }
            }
        };
        ViewData["Title"] = "Users";
        ViewData["Subtitle"] = "Customers and staff who can sign in.";
        return View(vm);
    }

    // ------------------------------------------------------------- details
    public async Task<IActionResult> Details(int id)
    {
        var u = await Db.Users.AsNoTracking().Where(x => x.UserId == id)
            .Select(x => new UserRow
            {
                UserId = x.UserId, Username = x.Username, Email = x.Email,
                Role = x.Role.RoleName, IsActive = x.IsActive == true, CreatedAt = x.CreatedAt
            }).FirstOrDefaultAsync();
        if (u is null) return NotFound();

        var vm = new UserDetailsVm { User = u, IsSelf = u.UserId == CurrentUserId };

        var cust = await Db.Customers.AsNoTracking().Where(c => c.UserId == id)
            .Select(c => new { c.CustomerId, c.FullName, c.Phone, City = c.City.CityName })
            .FirstOrDefaultAsync();
        if (cust is not null)
        {
            vm.CustomerName = cust.FullName;
            vm.CustomerPhone = cust.Phone;
            vm.CustomerCity = cust.City;
            vm.Orders = await Db.Orders.AsNoTracking()
                .Where(o => o.CustomerId == cust.CustomerId)
                .OrderByDescending(o => o.OrderDate).Take(10)
                .Select(o => new AdminOrderRow
                {
                    OrderId = o.OrderId, CustomerName = o.Customer.FullName,
                    TypeName = o.ConnectionType.Name, PlanName = o.Plan.PlanName,
                    Connections = o.NumberOfConnections, Payable = o.DepositPayable,
                    Status = o.Status, OrderDate = o.OrderDate
                }).ToListAsync();
        }

        var emp = await Db.Set<Employee>().AsNoTracking().Where(e => e.UserId == id)
            .Select(e => new { e.FullName, e.Designation }).FirstOrDefaultAsync();
        if (emp is not null)
        {
            vm.EmployeeName = emp.FullName;
            vm.EmployeeDesignation = emp.Designation;
        }

        // Activity = admin actions done TO this user plus anything this user did as an admin.
        var key = id.ToString();
        vm.Activity = await Db.AuditLogs.AsNoTracking()
            .Where(a => (a.EntityType == "User" && a.EntityId == key) || a.UserId == id)
            .OrderByDescending(a => a.CreatedAt).Take(20)
            .Select(a => new AuditRow
            {
                CreatedAt = a.CreatedAt, Username = a.Username, Action = a.Action,
                EntityType = a.EntityType, EntityId = a.EntityId, Details = a.Details, IpAddress = a.IpAddress
            }).ToListAsync();

        ViewData["Title"] = u.Username;
        ViewData["Subtitle"] = "User profile, orders and activity.";
        return View(vm);
    }

    // ---------------------------------------------------------------- edit
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var user = await Db.Users.AsNoTracking().Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == id);
        if (user is null) return NotFound();

        var vm = new UserEditVm
        {
            UserId = user.UserId, Username = user.Username, Email = user.Email,
            RoleId = user.RoleId, RoleName = user.Role.RoleName, IsActive = user.IsActive == true,
            RoleLocked = user.Role.RoleName == RoleNames.Customer || user.UserId == CurrentUserId
        };
        vm.Roles = await RoleListAsync(includeCustomer: false);
        ViewData["Title"] = "Edit " + user.Username;
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UserEditVm vm)
    {
        var user = await Db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == vm.UserId);
        if (user is null) return NotFound();

        var isCustomer = user.Role.RoleName == RoleNames.Customer;
        var isSelf = user.UserId == CurrentUserId;
        vm.Username = user.Username;
        vm.RoleName = user.Role.RoleName;
        vm.RoleLocked = isCustomer || isSelf;

        var email = (vm.Email ?? "").Trim();
        if (await Db.Users.AnyAsync(u => u.Email == email && u.UserId != user.UserId))
            ModelState.AddModelError(nameof(vm.Email), "Another user already has this email.");

        // Role rules: customers stay customers; nobody can change their own role; staff can't become customers.
        var newRoleId = vm.RoleLocked ? user.RoleId : vm.RoleId;
        string newRoleName = user.Role.RoleName;
        if (newRoleId != user.RoleId)
        {
            var target = await Db.Roles.FirstOrDefaultAsync(r => r.RoleId == newRoleId);
            if (target is null || target.RoleName == RoleNames.Customer)
                ModelState.AddModelError(nameof(vm.RoleId), "Choose a staff role.");
            else
                newRoleName = target.RoleName;
        }

        // Never lock the system out of its last admin.
        var newActive = isSelf ? true : vm.IsActive;
        var losesAdmin = user.Role.RoleName == RoleNames.Admin && (newRoleName != RoleNames.Admin || !newActive);
        if (losesAdmin && !await OtherActiveAdminExistsAsync(user.UserId))
            ModelState.AddModelError("", "This is the only active admin. Create another admin first.");

        if (!ModelState.IsValid)
        {
            vm.Roles = await RoleListAsync(includeCustomer: false);
            ViewData["Title"] = "Edit " + user.Username;
            return View(vm);
        }

        var changes = new List<string>();
        if (user.Email != email) { changes.Add($"email {user.Email} -> {email}"); user.Email = email; }
        if (user.RoleId != newRoleId)
        {
            Audit.Record("User.RoleChanged", "User", user.UserId.ToString(), $"{user.Role.RoleName} -> {newRoleName}");
            user.RoleId = newRoleId;
        }
        if ((user.IsActive == true) != newActive)
        {
            Audit.Record(newActive ? "User.Activated" : "User.Suspended", "User", user.UserId.ToString(), user.Username);
            user.IsActive = newActive;
        }
        if (changes.Count > 0)
            Audit.Record("User.Edited", "User", user.UserId.ToString(), string.Join("; ", changes));

        await Db.SaveChangesAsync();
        TempData["Flash"] = "Saved changes to " + user.Username + ".";
        return RedirectToAction(nameof(Details), new { id = user.UserId });
    }

    // ------------------------------------------------- suspend / activate
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, bool activate)
    {
        var user = await Db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == id);
        if (user is null) return NotFound();

        if (!activate)
        {
            if (user.UserId == CurrentUserId)
            {
                TempData["FlashError"] = "You cannot suspend your own account.";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (user.Role.RoleName == RoleNames.Admin && !await OtherActiveAdminExistsAsync(user.UserId))
            {
                TempData["FlashError"] = "This is the only active admin. Create another admin first.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        user.IsActive = activate;
        Audit.Record(activate ? "User.Activated" : "User.Suspended", "User", id.ToString(), user.Username);
        await Db.SaveChangesAsync();
        TempData["Flash"] = activate ? user.Username + " can sign in again." : user.Username + " is suspended and cannot sign in.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // ------------------------------------------------------ password reset
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(int id)
    {
        var user = await Db.Users.FirstOrDefaultAsync(u => u.UserId == id);
        if (user is null) return NotFound();

        var temp = MakeTemporaryPassword();
        user.PasswordHash = _hasher.HashPassword(user, temp);
        Audit.Record("User.PasswordReset", "User", id.ToString(), user.Username);
        await Db.SaveChangesAsync();

        // Shown once on the next page. The system stores only the hash.
        TempData["TempPassword"] = temp;
        return RedirectToAction(nameof(Details), new { id });
    }

    // -------------------------------------------------------------- create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new UserCreateVm { Roles = await RoleListAsync(includeCustomer: false) };
        ViewData["Title"] = "New staff account";
        ViewData["Subtitle"] = "Customers register themselves on the public site.";
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserCreateVm vm)
    {
        var username = (vm.Username ?? "").Trim();
        var email = (vm.Email ?? "").Trim();

        var role = await Db.Roles.FirstOrDefaultAsync(r => r.RoleId == vm.RoleId);
        if (role is null || role.RoleName == RoleNames.Customer)
            ModelState.AddModelError(nameof(vm.RoleId), "Choose a staff role.");
        if (await Db.Users.AnyAsync(u => u.Username == username))
            ModelState.AddModelError(nameof(vm.Username), "That username is taken.");
        if (await Db.Users.AnyAsync(u => u.Email == email))
            ModelState.AddModelError(nameof(vm.Email), "That email is already used.");

        if (!ModelState.IsValid || role is null)
        {
            vm.Roles = await RoleListAsync(includeCustomer: false);
            ViewData["Title"] = "New staff account";
            return View(vm);
        }

        var user = new UserEntity { Username = username, Email = email, RoleId = role.RoleId, IsActive = true };
        user.PasswordHash = _hasher.HashPassword(user, vm.Password);
        Db.Users.Add(user);
        await Db.SaveChangesAsync();

        Audit.Record("User.Created", "User", user.UserId.ToString(), $"{username} as {role.RoleName}");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Created {role.RoleName} account '{username}'.";
        return RedirectToAction(nameof(Details), new { id = user.UserId });
    }

    // ------------------------------------------------------------- helpers
    private async Task<bool> OtherActiveAdminExistsAsync(int excludeUserId) =>
        await Db.Users.AnyAsync(u => u.UserId != excludeUserId
            && u.Role.RoleName == RoleNames.Admin && u.IsActive == true);

    private async Task<List<SelectListItem>> RoleListAsync(bool includeCustomer)
    {
        var roles = await Db.Roles.AsNoTracking().OrderBy(r => r.RoleId).ToListAsync();
        return roles
            .Where(r => includeCustomer || r.RoleName != RoleNames.Customer)
            .Select(r => includeCustomer
                ? new SelectListItem(r.RoleName, r.RoleName)          // list filter uses the name
                : new SelectListItem(r.RoleName, r.RoleId.ToString())) // forms use the id
            .ToList();
    }

    private static string MakeTemporaryPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
        var buf = new char[10];
        for (var i = 0; i < buf.Length; i++) buf[i] = chars[RandomNumberGenerator.GetInt32(chars.Length)];
        return new string(buf) + "#7";
    }
}
