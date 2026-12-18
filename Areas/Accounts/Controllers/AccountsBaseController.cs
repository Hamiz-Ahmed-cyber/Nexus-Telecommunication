using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Accounts.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Accounts.Controllers;

/// <summary>
/// Base for every controller in the Accounts area.
/// - The two attributes lock the whole area to the Accounts role.
/// - It finds (or creates) the Employees row of the signed-in officer once per request.
/// - It holds the helpers several controllers share: local time, month ranges,
///   marking overdue invoices, and the projections that turn invoices and payments into list rows.
/// </summary>
[Area("Accounts")]
[Authorize(Roles = RoleNames.Accounts)]
public abstract class AccountsBaseController : Controller
{
    protected readonly NexusDbContext Db;
    protected readonly AuditService Audit;

    protected AccStaff Staff { get; private set; } = new(0, "");

    protected AccountsBaseController(NexusDbContext db, AuditService audit)
    {
        Db = db;
        Audit = audit;
    }

    protected int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Staff = await LoadStaffAsync();
        ViewData["StaffName"] = Staff.FullName;
        await next();
    }

    private async Task<AccStaff> LoadStaffAsync()
    {
        var uid = CurrentUserId;
        var emp = await Db.Set<Employee>().Where(e => e.UserId == uid).FirstOrDefaultAsync();
        if (emp is null)
        {
            emp = new Employee
            {
                UserId = uid,
                FullName = User.Identity?.Name ?? "Accounts officer",
                Designation = "Accounts Officer"
            };
            Db.Set<Employee>().Add(emp);
            try
            {
                await Db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Two requests raced to create the row (UserId is unique). Use the winner's row.
                Db.Entry(emp).State = EntityState.Detached;
                emp = await Db.Set<Employee>().FirstAsync(e => e.UserId == uid);
            }
        }
        return new AccStaff(emp.EmployeeId, emp.FullName);
    }

    // ------------------------------------------------------------------ time

    private static TimeZoneInfo? _tz;
    private static TimeZoneInfo? Tz()
    {
        if (_tz is not null) return _tz;
        foreach (var id in new[] { "Pakistan Standard Time", "Asia/Karachi" })
        {
            try { return _tz = TimeZoneInfo.FindSystemTimeZoneById(id); } catch (TimeZoneNotFoundException) { }
        }
        return null;
    }

    protected static DateTime LocalNow() =>
        Tz() is { } tz ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz) : DateTime.UtcNow;

    protected static DateTime ToLocal(DateTime utc) =>
        Tz() is { } tz ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz) : utc;

    protected static DateOnly LocalToday() => DateOnly.FromDateTime(LocalNow());

    /// <summary>The UTC instants that bound a local calendar range [fromLocal, toLocalExclusive).</summary>
    protected static (DateTime FromUtc, DateTime ToUtc) UtcRange(DateTime fromLocal, DateTime toLocalExclusive)
    {
        if (Tz() is not { } tz) return (fromLocal, toLocalExclusive);
        return (TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(fromLocal, DateTimeKind.Unspecified), tz),
                TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(toLocalExclusive, DateTimeKind.Unspecified), tz));
    }

    /// <summary>Parses "yyyy-MM" into the first day of that month.</summary>
    protected static DateOnly? ParseMonth(string? text) =>
        DateOnly.TryParseExact((text ?? "") + "-01", "yyyy-MM-dd", out var d) ? d : null;

    protected static string MonthText(DateOnly d) => d.ToString("yyyy-MM");

    // ------------------------------------------------------------------ overdue

    /// <summary>Unpaid invoices whose due date has passed become Overdue. Cheap and safe to repeat.</summary>
    protected async Task MarkOverdueAsync()
    {
        var today = LocalToday();
        await Db.Set<Invoice>()
            .Where(i => i.Status == InvoiceStatus.Unpaid && i.DueDate < today)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvoiceStatus.Overdue));
    }

    // ------------------------------------------------------------------ projections

    protected IQueryable<InvoiceRow> ToInvoiceRows(IQueryable<Invoice> invoices) =>
        invoices.Select(i => new InvoiceRow
        {
            InvoiceId = i.InvoiceId,
            AccountId = i.AccountId,
            CustomerName = i.Account.Customer.FullName,
            BillingMonth = i.BillingMonth,
            DueDate = i.DueDate,
            Total = i.TotalAmount,
            Paid = Db.Set<Payment>().Where(p => p.InvoiceId == i.InvoiceId).Sum(p => (decimal?)p.Amount) ?? 0m,
            Status = i.Status
        });

    protected IQueryable<AccPaymentRow> ToPaymentRows(IQueryable<Payment> payments) =>
        payments.Select(p => new AccPaymentRow
        {
            PaymentId = p.PaymentId,
            PaidAt = p.PaidAt,
            Type = p.PaymentType,
            OrderId = p.OrderId,
            InvoiceId = p.InvoiceId,
            Customer =
                Db.Orders.Where(o => o.OrderId == p.OrderId).Select(o => o.Customer.FullName).FirstOrDefault()
                ?? Db.Set<Invoice>().Where(i => i.InvoiceId == p.InvoiceId)
                       .Select(i => i.Account.Customer.FullName).FirstOrDefault()
                ?? "",
            Amount = p.Amount,
            Method = p.Method,
            ReceivedBy = Db.Users.Where(u => u.UserId == p.ReceivedByUserId).Select(u => u.Username).FirstOrDefault() ?? ""
        });

    protected IQueryable<DepositRow> ToDepositRows(IQueryable<Order> orders) =>
        orders.Select(o => new DepositRow
        {
            OrderId = o.OrderId,
            CustomerName = o.Customer.FullName,
            Phone = o.Customer.Phone,
            TypeName = o.ConnectionType.Name,
            Connections = o.NumberOfConnections,
            Payable = o.DepositPayable,
            Paid = Db.Set<Payment>()
                .Where(p => p.OrderId == o.OrderId && p.PaymentType == "SecurityDeposit")
                .Sum(p => (decimal?)p.Amount) ?? 0m,
            Status = o.Status,
            OrderDate = o.OrderDate
        });

    /// <summary>Orders (not cancelled) whose deposit has not been paid in full.</summary>
    protected IQueryable<Order> OrdersWithDepositDue() =>
        Db.Orders.Where(o => o.Status != OrderStatus.Cancelled
            && o.DepositPayable > (Db.Set<Payment>()
                .Where(p => p.OrderId == o.OrderId && p.PaymentType == "SecurityDeposit")
                .Sum(p => (decimal?)p.Amount) ?? 0m));

    /// <summary>Orders (not cancelled) whose deposit has been paid in full.</summary>
    protected IQueryable<Order> OrdersWithDepositPaid() =>
        Db.Orders.Where(o => o.Status != OrderStatus.Cancelled
            && o.DepositPayable <= (Db.Set<Payment>()
                .Where(p => p.OrderId == o.OrderId && p.PaymentType == "SecurityDeposit")
                .Sum(p => (decimal?)p.Amount) ?? 0m));

    /// <summary>What is still owed on a set of invoices: total billed minus payments made against them.</summary>
    protected async Task<decimal> BalanceOfAsync(IQueryable<Invoice> invoices)
    {
        var billed = await invoices.SumAsync(i => (decimal?)i.TotalAmount) ?? 0m;
        var paid = await Db.Set<Payment>()
            .Where(p => p.InvoiceId != null && invoices.Any(i => i.InvoiceId == p.InvoiceId))
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;
        return Math.Max(0m, billed - paid);
    }

    /// <summary>Allowed payment methods. Anything else is turned into Cash.</summary>
    protected static readonly string[] Methods = { "Cash", "Card", "Bank transfer" };
    protected static string CleanMethod(string? m) => Methods.Contains(m) ? m! : "Cash";
}
