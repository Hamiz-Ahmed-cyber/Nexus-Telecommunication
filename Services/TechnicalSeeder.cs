using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// Gives the Technical area something to work with on a fresh database:
/// a sample technician account, and (only if there is no equipment at all) one vendor with
/// a modem and a router in stock, so provisioning can be tried. Safe to run every start.
/// </summary>
public static class TechnicalSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<NexusDbContext>();
        var config = services.GetRequiredService<IConfiguration>();

        await SeedStockAsync(db);

        var role = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == RoleNames.Technical);
        if (role is null)
        {
            Console.WriteLine("Technical seeder skipped: the Roles table has no 'TechnicalStaff' row.");
            return;
        }
        if (await db.Users.AnyAsync(u => u.RoleId == role.RoleId)) return;

        var username = config["Seed:TechUsername"] ?? "tech1";
        var password = config["Seed:TechPassword"] ?? "Tech@123";

        var user = new User { Username = username, Email = "tech1@nexus.test", RoleId = role.RoleId, IsActive = true };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.Set<Employee>().Add(new Employee
        {
            UserId = user.UserId,
            FullName = "Usman Tariq",
            Phone = "0300-2222222",
            Designation = "Field Technician"
        });
        await db.SaveChangesAsync();
        Console.WriteLine($"Technician seeded: username '{username}'. Change the password after first login.");
    }

    private static async Task SeedStockAsync(NexusDbContext db)
    {
        if (await db.Set<Equipment>().AnyAsync()) return;

        var vendor = await db.Set<Vendor>().OrderBy(v => v.VendorId).FirstOrDefaultAsync();
        if (vendor is null)
        {
            vendor = new Vendor { Name = "Sample Networks Ltd", ContactPerson = "Sales Desk", Phone = "021-1111111" };
            db.Set<Vendor>().Add(vendor);
            await db.SaveChangesAsync();
        }

        db.Set<Equipment>().AddRange(
            new Equipment { VendorId = vendor.VendorId, EquipmentType = "Modem", Model = "V.92 Dial-Up Modem", UnitPrice = 18m, MonthlyCharge = 1m, QuantityInStock = 40 },
            new Equipment { VendorId = vendor.VendorId, EquipmentType = "Router", Model = "Wi-Fi 6 Optical Router", UnitPrice = 65m, MonthlyCharge = 3m, QuantityInStock = 25 });
        await db.SaveChangesAsync();
    }
}
