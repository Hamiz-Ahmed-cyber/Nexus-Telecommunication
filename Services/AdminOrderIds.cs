using System.Data;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;

namespace Nexus.Services;

/// <summary>Order ID (type letter + 10 digits) from the SQL sequences, and the deposit rules.</summary>
public static class AdminOrderIds
{
    /// <param name="typeCode">D, B or T</param>
    public static async Task<string> NextOrderIdAsync(NexusDbContext db, string typeCode)
    {
        var letter = (typeCode ?? "").Trim().ToUpperInvariant();
        if (letter != "D" && letter != "B" && letter != "T")
            throw new InvalidOperationException("Unknown connection type code.");

        // NEXT VALUE FOR can't be composed inside an EF query, so use a plain command.
        // If an order with that number already exists (created by older code that did not use the
        // sequence), skip to the next number instead of failing.
        await db.Database.OpenConnectionAsync();
        try
        {
            for (var attempt = 0; attempt < 100; attempt++)
            {
                using var cmd = db.Database.GetDbConnection().CreateCommand();
                cmd.CommandText = $"SELECT NEXT VALUE FOR dbo.seq_Order_{letter}";
                var value = await cmd.ExecuteScalarAsync();
                var id = letter + Convert.ToInt64(value).ToString("D10");
                if (!await db.Orders.AnyAsync(o => o.OrderId == id)) return id;
            }
            throw new InvalidOperationException(
                $"No free Order ID found. Run the sequence resync script for seq_Order_{letter}.");
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    /// <summary>Corporate deposit discount. Ranges in the brief overlap; the lower bound counts.</summary>
    public static (decimal Gross, decimal Percent, decimal Payable) Deposit(decimal perConnection, int connections, bool corporate)
    {
        decimal percent = 0;
        if (corporate)
        {
            if (connections > 50) percent = 100;
            else if (connections >= 25) percent = 75;
            else if (connections >= 15) percent = 50;
            else if (connections >= 10) percent = 25;
        }
        var gross = perConnection * connections;
        var payable = Math.Round(gross * (100 - percent) / 100m, 2);
        return (gross, percent, payable);
    }
}