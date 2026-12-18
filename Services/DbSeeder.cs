using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// Runs once at startup. Ensures essential lookup data (Roles, Cities, ConnectionTypes, Plans)
/// and a test customer (username customer1) exist, so you can test guest orders and the Customer panel immediately.
/// Safe to run many times.
/// </summary>
public static class DbSeeder
{
    public const string TestUsername = "customer1";
    public const string TestPassword = "Customer@123";

    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<NexusDbContext>();
        var auth = services.GetRequiredService<AuthService>();

        // 1. Roles
        if (!await db.Roles.AnyAsync())
        {
            db.Roles.AddRange(
                new Role { RoleName = RoleNames.Customer },
                new Role { RoleName = RoleNames.Admin },
                new Role { RoleName = RoleNames.Retail },
                new Role { RoleName = RoleNames.Technical },
                new Role { RoleName = RoleNames.Accounts }
            );
            await db.SaveChangesAsync();
        }

        // 2. Cities
        if (!await db.Cities.AnyAsync())
        {
            db.Cities.AddRange(
                new City { CityName = "Karachi", CityCode = "KHI" },
                new City { CityName = "Lahore", CityCode = "LHE" },
                new City { CityName = "Islamabad", CityCode = "ISB" },
                new City { CityName = "Rawalpindi", CityCode = "RWP" }
            );
            await db.SaveChangesAsync();
        }

        // 3. Connection Types
        if (!await db.ConnectionTypes.AnyAsync())
        {
            db.ConnectionTypes.AddRange(
                new ConnectionType { Code = "B", Name = "Broadband", SecurityDeposit = 50.00m },
                new ConnectionType { Code = "D", Name = "Dial-up", SecurityDeposit = 25.00m },
                new ConnectionType { Code = "T", Name = "Landline", SecurityDeposit = 30.00m }
            );
            await db.SaveChangesAsync();
        }

        // 4. Plans
        if (!await db.Plans.AnyAsync())
        {
            var bb = await db.ConnectionTypes.FirstAsync(c => c.Code == "B");
            var dial = await db.ConnectionTypes.FirstAsync(c => c.Code == "D");
            var land = await db.ConnectionTypes.FirstAsync(c => c.Code == "T");

            db.Plans.AddRange(
                new Plan { ConnectionTypeId = bb.ConnectionTypeId, PlanName = "Nexus Fibre 100 Mbps", BillingMode = "UnlimitedMonthly", BaseRate = 49.99m, IsActive = true },
                new Plan { ConnectionTypeId = bb.ConnectionTypeId, PlanName = "Nexus Fibre 50 Mbps", BillingMode = "UnlimitedMonthly", BaseRate = 34.99m, IsActive = true },
                new Plan { ConnectionTypeId = bb.ConnectionTypeId, PlanName = "Nexus Gigabit 300 Mbps", BillingMode = "UnlimitedMonthly", BaseRate = 79.99m, IsActive = true },
                new Plan { ConnectionTypeId = dial.ConnectionTypeId, PlanName = "Nexus Classic Dial-Up Basic", BillingMode = "Hourly", BaseRate = 12.00m, IsActive = true },
                new Plan { ConnectionTypeId = dial.ConnectionTypeId, PlanName = "Nexus Dial-Up Night Owl", BillingMode = "UnlimitedMonthly", BaseRate = 19.99m, IsActive = true },
                new Plan { ConnectionTypeId = land.ConnectionTypeId, PlanName = "Nexus Crystal Voice Home", BillingMode = "LandlineRental", BaseRate = 15.00m, LocalCallRate = 0.05m, StdCallRate = 0.15m, IsActive = true },
                new Plan { ConnectionTypeId = land.ConnectionTypeId, PlanName = "Nexus Crystal Voice Business", BillingMode = "LandlineRental", BaseRate = 29.99m, LocalCallRate = 0.03m, StdCallRate = 0.10m, IsActive = true }
            );
            await db.SaveChangesAsync();
        }

        // 5. Test Customer User
        if (await db.Users.AnyAsync(u => u.Username == TestUsername)) return;

        var role = await db.Roles.FirstOrDefaultAsync(r => r.RoleName == RoleNames.Customer);
        var city = await db.Cities.OrderBy(c => c.CityId).FirstOrDefaultAsync();
        if (role is null || city is null)
        {
            return;
        }

        var user = new User
        {
            Username = TestUsername,
            Email = "customer1@nexus.test",
            RoleId = role.RoleId,
            IsActive = true
        };
        user.PasswordHash = auth.Hash(user, TestPassword);
        db.Users.Add(user);
        await db.SaveChangesAsync();

        db.Customers.Add(new Customer
        {
            UserId = user.UserId,
            FullName = "Ayesha Khan",
            Phone = "0300-0000000",
            Address = "House 1, Test Street",
            CityId = city.CityId,
            CustomerType = "Individual",
            Email = "customer1@nexus.test"
        });
        await db.SaveChangesAsync();
    }
}
