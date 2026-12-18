using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Accounts.ViewModels;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Accounts.Controllers;

/// <summary>Every payment received (deposits and bills), and the printable receipt for each one.</summary>
public class PaymentsController : AccountsBaseController
{
    private const int PageSize = 20;

    public PaymentsController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index(string? type, string? method, string? from, string? to, string? q, int page = 1)
    {
        var query = Db.Set<Payment>().AsNoTracking().AsQueryable();

        if (type is "SecurityDeposit" or "Bill") query = query.Where(p => p.PaymentType == type);
        if (!string.IsNullOrEmpty(method) && Methods.Contains(method)) query = query.Where(p => p.Method == method);

        // The dates are local (Pakistan) days; the database stores UTC.
        if (DateTime.TryParse(from, out var f))
        {
            var fromUtc = UtcRange(f.Date, f.Date.AddDays(1)).FromUtc;
            query = query.Where(p => p.PaidAt >= fromUtc);
        }
        if (DateTime.TryParse(to, out var t))
        {
            var toUtc = UtcRange(t.Date, t.Date.AddDays(1)).ToUtc;
            query = query.Where(p => p.PaidAt < toUtc);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p => p.OrderId == term
                || Db.Orders.Any(o => o.OrderId == p.OrderId && o.Customer.FullName.Contains(term))
                || Db.Set<Invoice>().Any(i => i.InvoiceId == p.InvoiceId
                    && (i.AccountId.Contains(term) || i.Account.Customer.FullName.Contains(term))));
        }
                    
        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await ToPaymentRows(query).OrderByDescending(p => p.PaidAt)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        var vm = new PaymentListVm
        {
            Rows = rows, Type = type, Method = method, From = from, To = to, Q = q,
            PageTotal = rows.Sum(r => r.Amount),
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Payments",
                Query = new Dictionary<string, string?>
                    { ["type"] = type, ["method"] = method, ["from"] = from, ["to"] = to, ["q"] = q }
            }
        };
        ViewData["Title"] = "Payments";
        ViewData["Subtitle"] = "Everything received. Open any line for its receipt.";
        return View(vm);
    }

    /// <summary>A printable slip for one payment.</summary>
    public async Task<IActionResult> Receipt(int id)
    {
        var p = await Db.Set<Payment>().AsNoTracking().FirstOrDefaultAsync(x => x.PaymentId == id);
        if (p is null) return NotFound();

        var vm = new ReceiptVm
        {
            PaymentId = p.PaymentId, PaidAt = p.PaidAt, Amount = p.Amount, Method = p.Method,
            Type = AccUi.TypeLabel(p.PaymentType),
            ReceivedBy = await Db.Users.Where(u => u.UserId == p.ReceivedByUserId).Select(u => u.Username).FirstOrDefaultAsync() ?? ""
        };

        if (p.PaymentType == "SecurityDeposit" && p.OrderId is not null)
        {
            var o = await Db.Orders.AsNoTracking().Where(x => x.OrderId == p.OrderId)
                .Select(x => new { x.OrderId, x.DepositPayable, Customer = x.Customer.FullName, Type = x.ConnectionType.Name, x.NumberOfConnections })
                .FirstAsync();
            vm.Reference = "Order " + o.OrderId;
            vm.CustomerName = o.Customer;
            vm.Description = $"Security deposit, {o.Type} x {o.NumberOfConnections}";
            vm.DueTotal = o.DepositPayable;
            vm.PaidToDate = await Db.Set<Payment>()
                .Where(x => x.OrderId == o.OrderId && x.PaymentType == "SecurityDeposit" && x.PaymentId <= p.PaymentId)
                .SumAsync(x => (decimal?)x.Amount) ?? 0m;
        }
        else if (p.InvoiceId is int invId)
        {
            var i = await Db.Set<Invoice>().AsNoTracking().Where(x => x.InvoiceId == invId)
                .Select(x => new { x.InvoiceId, x.AccountId, x.BillingMonth, x.TotalAmount, Customer = x.Account.Customer.FullName })
                .FirstAsync();
            vm.Reference = $"Invoice #{i.InvoiceId} ({i.AccountId})";
            vm.CustomerName = i.Customer;
            vm.Description = "Monthly bill for " + AccUi.Month(i.BillingMonth);
            vm.DueTotal = i.TotalAmount;
            vm.PaidToDate = await Db.Set<Payment>()
                .Where(x => x.InvoiceId == invId && x.PaymentId <= p.PaymentId)
                .SumAsync(x => (decimal?)x.Amount) ?? 0m;
        }
        return View(vm);
    }
}
