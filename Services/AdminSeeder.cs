using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// There is NO public admin sign-up. The first admin is created here, once, when the app starts
/// and no active Admin exists. Change the password after the first login.
/// Override the defaults in appsettings.json:  "Seed": { "AdminUsername": "...", "AdminPassword": "..." }
/// </summary>
public static class AdminSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<NexusDbContext>();
        var config = services.GetRequiredService<IConfiguration>();

        var role = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == RoleNames.Admin);
        if (role is null)
        {
            Console.WriteLine("Admin seeder skipped: the Roles table has no 'Admin' row.");
            return;
        }

        if (await db.Users.AnyAsync(u => u.RoleId == role.RoleId)) return;

        var username = config["Seed:AdminUsername"] ?? "admin";
        var password = config["Seed:AdminPassword"] ?? "Admin@12345";

        var user = new User
        {
            Username = username,
            Email = "admin@nexus.test",
            RoleId = role.RoleId,
            IsActive = true
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        Console.WriteLine($"Admin seeded: username '{username}'. Change the password after first login.");
    }
}
