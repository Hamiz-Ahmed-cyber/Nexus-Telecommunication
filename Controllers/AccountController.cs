using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;
using Nexus.ViewModels;

namespace Nexus.Controllers;

public class LoginVm
{
    [Required(ErrorMessage = "Enter your username.")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "Enter your password.")]
    public string Password { get; set; } = "";
}

public class AccountController : Controller
{
    private readonly AuthService _auth;
    private readonly NexusDbContext _db;

    public AccountController(AuthService auth, NexusDbContext db)
    {
        _auth = auth;
        _db = db;
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var role = User.FindFirstValue(ClaimTypes.Role) ?? "";
         return RedirectToRoleHome(role);
        }

        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginVm());
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVm vm, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid) return View(vm);

        var user = await _auth.ValidateAsync(vm.Username.Trim(), vm.Password);
        if (user is null)
        {
            ModelState.AddModelError("", "That username or password is not right. Check both and try again.");
            return View(vm);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role.RoleName)
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(principal);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToRoleHome(user.Role.RoleName);
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Register()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard", new { area = "Customer" });
        }

        var vm = new RegisterVm
        {
            Cities = await GetCitiesSelectListAsync()
        };
        return View(vm);
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        vm.Cities = await GetCitiesSelectListAsync();

        if (string.Equals(vm.CustomerType, "Corporate", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(vm.CompanyName))
        {
            ModelState.AddModelError(nameof(vm.CompanyName), "Company Name is required for corporate accounts.");
        }

        if (!ModelState.IsValid) return View(vm);

        var trimmedUsername = vm.Username.Trim();
        var trimmedEmail = vm.Email.Trim();

        if (await _db.Users.AnyAsync(u => u.Username == trimmedUsername))
        {
            ModelState.AddModelError(nameof(vm.Username), "That username is already taken. Please choose another.");
            return View(vm);
        }

        if (await _db.Users.AnyAsync(u => u.Email == trimmedEmail))
        {
            ModelState.AddModelError(nameof(vm.Email), "An account with that email already exists. Please sign in instead.");
            return View(vm);
        }

        var customerRole = await _db.Roles.FirstOrDefaultAsync(r => r.RoleName == RoleNames.Customer);
        if (customerRole is null)
        {
            customerRole = new Role { RoleName = RoleNames.Customer };
            _db.Roles.Add(customerRole);
            await _db.SaveChangesAsync();
        }

        var user = new User
        {
            Username = trimmedUsername,
            Email = trimmedEmail,
            RoleId = customerRole.RoleId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _auth.Hash(user, vm.Password);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        var customer = new Customer
        {
            UserId = user.UserId,
            FullName = vm.FullName.Trim(),
            Email = trimmedEmail,
            Phone = vm.Phone.Trim(),
            Address = vm.Address.Trim(),
            CityId = vm.CityId.Value,
            CustomerType = vm.CustomerType,
            CompanyName = string.Equals(vm.CustomerType, "Corporate", StringComparison.OrdinalIgnoreCase) ? vm.CompanyName?.Trim() : null,
            CreatedAt = DateTime.UtcNow
        };
        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();

        // Bonus: Link any prior guest orders that used this exact email or phone
        var guestOrders = await _db.Orders
            .Include(o => o.Customer)
            .Where(o => o.Customer.UserId == null && (o.Customer.Email == trimmedEmail || o.Customer.Phone == customer.Phone))
            .ToListAsync();

        foreach (var order in guestOrders)
        {
            order.CustomerId = customer.CustomerId;
        }
        if (guestOrders.Count > 0)
        {
            await _db.SaveChangesAsync();
        }

        // Sign in immediately
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, RoleNames.Customer)
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(principal);

        TempData["SuccessMessage"] = $"Welcome to Nexus, {customer.FullName}! Your account has been registered successfully.";
        return RedirectToAction("Index", "Dashboard", new { area = "Customer" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction("Login");
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private async Task<List<SelectListItem>> GetCitiesSelectListAsync()
    {
        return await _db.Cities
            .OrderBy(c => c.CityName)
            .Select(c => new SelectListItem
            {
                Value = c.CityId.ToString(),
                Text = $"{c.CityName} ({c.CityCode.Trim()})"
            })
            .ToListAsync();

    }
    private IActionResult RedirectToRoleHome(string role) => role switch
    {
            RoleNames.Admin => RedirectToAction("Index", "Dashboard", new { area = "Admin" }),
            RoleNames.Retail => RedirectToAction("Index", "Dashboard", new { area = "Retail" }),
            RoleNames.Technical => RedirectToAction("Index", "Dashboard", new { area = "Technical" }),
            RoleNames.Customer => RedirectToAction("Index", "Dashboard", new { area = "Customer" }),
            RoleNames.Accounts => RedirectToAction("Index", "Dashboard", new { area = "Accounts" }),
        _ => RedirectToAction("Index", "Home")
};

}
