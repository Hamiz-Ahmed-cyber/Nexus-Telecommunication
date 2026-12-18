using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// Makes sure the Retail area has something to work with on a fresh database:
/// one outlet, and one sample retail employee (user + employee profile) if none exists.
/// Safe to run every start. Change the sample password after first login.
/// </summary>
public static class RetailSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<NexusDbContext>();
        var config = services.GetRequiredService<IConfiguration>();

        var outlet = await db.Set<Outlet>().OrderBy(o => o.OutletId).FirstOrDefaultAsync();
        if (outlet is null)
        {
            var city = await db.Cities.OrderBy(c => c.CityId).FirstOrDefaultAsync();
            if (city is null)
            {
                Console.WriteLine("Retail seeder skipped: the Cities table is empty.");
                return;
            }
            outlet = new Outlet
            {
                Name = "Nexus Main Outlet",
                Address = "Main Boulevard",
                CityId = city.CityId,
                Phone = "021-0000000"
            };
            db.Set<Outlet>().Add(outlet);
            await db.SaveChangesAsync();
        }

        var role = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == RoleNames.Retail);
        if (role is null)
        {
            Console.WriteLine("Retail seeder skipped: the Roles table has no 'RetailEmployee' row.");
            return;
        }
        if (await db.Users.AnyAsync(u => u.RoleId == role.RoleId)) return;

        var username = config["Seed:RetailUsername"] ?? "retail1";
        var password = config["Seed:RetailPassword"] ?? "Retail@123";

        var user = new User
        {
            Username = username,
            Email = "retail1@nexus.test",
            RoleId = role.RoleId,
            IsActive = true
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.Set<Employee>().Add(new Employee
        {
            UserId = user.UserId,
            FullName = "Sara Ahmed",
            Phone = "0300-1111111",
            Designation = "Retail Employee",
            OutletId = outlet.OutletId
        });
        await db.SaveChangesAsync();
        Console.WriteLine($"Retail employee seeded: username '{username}'. Change the password after first login.");
    }
}
