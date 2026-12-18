using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// Account ID = type letter (1) + city code (3 digits) + serial (12 digits) = 16 characters.
/// The serial comes from the SQL sequence seq_Account, so two connections can never share one.
/// </summary>
public static class AccountIds
{
    public static async Task<string> NextAsync(NexusDbContext db, string typeLetter, string cityCode)
    {
        var letter = (typeLetter ?? "").Trim().ToUpperInvariant();
        if (letter != "D" && letter != "B" && letter != "T")
            throw new InvalidOperationException("Unknown connection type code.");

        var city = (cityCode ?? "").Trim();
        if (city.Length != 3 || !city.All(char.IsDigit))
            throw new InvalidOperationException("The city code must be exactly 3 digits.");

        // NEXT VALUE FOR cannot be composed inside an EF query, so use a plain command.
        // Do NOT call this while an EF transaction is open on the same context: the command would
        // not be part of that transaction. Generate the IDs first, then begin the transaction.
        await db.Database.OpenConnectionAsync();
        try
        {
            for (var attempt = 0; attempt < 100; attempt++)
            {
                using var cmd = db.Database.GetDbConnection().CreateCommand();
                cmd.CommandText = "SELECT NEXT VALUE FOR dbo.seq_Account";
                var serial = Convert.ToInt64(await cmd.ExecuteScalarAsync());
                var id = letter + city + serial.ToString("D12");
                if (!await db.Set<Connection>().AnyAsync(c => c.AccountId == id)) return id;
            }
            throw new InvalidOperationException("No free Account ID found. Resync seq_Account.");
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
