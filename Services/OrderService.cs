using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

public record PricingBreakdown(
    decimal UnitDeposit,
    decimal TotalDeposit,
    decimal DiscountPercent,
    decimal DiscountAmount,
    decimal DepositPayable
);

public class OrderService
{
    private readonly NexusDbContext _db;

    public OrderService(NexusDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Calculates security deposit, corporate discount, and total deposit payable.
    /// Corporate customers receive a 10% discount on security deposits.
    /// </summary>
    public PricingBreakdown CalculatePricing(ConnectionType connectionType, string? customerType, int numberOfConnections)
    {
        if (numberOfConnections < 1) numberOfConnections = 1;

        var unitDeposit = connectionType.SecurityDeposit;
        var totalDeposit = unitDeposit * numberOfConnections;
        var isCorporate = string.Equals(customerType, "Corporate", StringComparison.OrdinalIgnoreCase);
        var discountPercent = isCorporate ? 10.0m : 0.0m;
        var discountAmount = Math.Round(totalDeposit * (discountPercent / 100.0m), 2);
        var depositPayable = Math.Max(0m, totalDeposit - discountAmount);

        return new PricingBreakdown(unitDeposit, totalDeposit, discountPercent, discountAmount, depositPayable);
    }

    /// <summary>
    /// Generates a strict 11-character Order ID (e.g. B0000000001, D0000000001, T0000000001).
    /// </summary>
    public async Task<string> GenerateOrderIdAsync(string connectionTypeCode)
    {
        var prefix = (string.IsNullOrWhiteSpace(connectionTypeCode) ? "B" : connectionTypeCode.Trim().ToUpperInvariant())[..1];

        // Find the maximum numeric suffix for orders with this prefix
        var existingOrderIds = await _db.Orders
            .Where(o => o.OrderId.StartsWith(prefix))
            .Select(o => o.OrderId)
            .ToListAsync();

        long maxNumber = 0;
        foreach (var id in existingOrderIds)
        {
            if (id.Length >= 2 && long.TryParse(id[1..], out var num))
            {
                if (num > maxNumber) maxNumber = num;
            }
        }

        var nextNumber = maxNumber + 1;
        var orderId = $"{prefix}{nextNumber:D10}";

        // Ensure collision safety
        while (await _db.Orders.AnyAsync(o => o.OrderId == orderId))
        {
            nextNumber++;
            orderId = $"{prefix}{nextNumber:D10}";
        }

        return orderId;
    }

    /// <summary>
    /// Places an order for either a guest or authenticated customer.
    /// </summary>
    public async Task<Order> PlaceOrderAsync(
        int customerId,
        int connectionTypeId,
        int planId,
        string installationAddress,
        int numberOfConnections,
        string? customerType)
    {
        var connectionType = await _db.ConnectionTypes.FindAsync(connectionTypeId)
            ?? throw new InvalidOperationException($"ConnectionType {connectionTypeId} not found.");

        var plan = await _db.Plans.FindAsync(planId)
            ?? throw new InvalidOperationException($"Plan {planId} not found.");

        var pricing = CalculatePricing(connectionType, customerType, numberOfConnections);
        var orderId = await GenerateOrderIdAsync(connectionType.Code);

        var order = new Order
        {
            OrderId = orderId,
            CustomerId = customerId,
            ConnectionTypeId = connectionTypeId,
            PlanId = planId,
            InstallationAddress = installationAddress.Trim(),
            NumberOfConnections = numberOfConnections,
            SecurityDeposit = pricing.TotalDeposit,
            DiscountPercent = pricing.DiscountPercent,
            DepositPayable = pricing.DepositPayable,
            Status = OrderStatus.Pending,
            OrderDate = DateTime.UtcNow
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        return order;
    }
}
