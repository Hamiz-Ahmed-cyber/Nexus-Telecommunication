using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// Creates a sample Accounts officer (user + employee profile) if no Accounts user exists yet.
/// Safe to run every start. Change the sample password after first login.
/// </summary>
public static class AccountsSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<NexusDbContext>();
        var config = services.GetRequiredService<IConfiguration>();

        var role = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == RoleNames.Accounts);
        if (role is null)
        {
            Console.WriteLine("Accounts seeder skipped: the Roles table has no 'Accounts' row.");
            return;
        }
        if (await db.Users.AnyAsync(u => u.RoleId == role.RoleId)) return;

        var username = config["Seed:AccountsUsername"] ?? "accounts1";
        var password = config["Seed:AccountsPassword"] ?? "Accounts@123";

        var user = new User { Username = username, Email = "accounts1@nexus.test", RoleId = role.RoleId, IsActive = true };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.Set<Employee>().Add(new Employee
        {
            UserId = user.UserId,
            FullName = "Sana Malik",
            Phone = "0300-3333333",
            Designation = "Accounts Officer"
        });
        await db.SaveChangesAsync();
        Console.WriteLine($"Accounts officer seeded: username '{username}'. Change the password after first login.");
    }
}
