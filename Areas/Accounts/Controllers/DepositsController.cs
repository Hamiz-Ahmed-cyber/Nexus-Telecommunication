using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Accounts.ViewModels;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Accounts.Controllers;

/// <summary>Security deposits: which orders still owe one, and recording the money when it arrives.</summary>
public class DepositsController : AccountsBaseController
{
    private const int PageSize = 15;

    public DepositsController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // view: due (still owing) / paid (fully paid) / all
    public async Task<IActionResult> Index(string view = "due", string? q = null, int page = 1)
    {
        if (view != "paid" && view != "all") view = "due";

        IQueryable<Order> query = view switch
        {
            "due" => OrdersWithDepositDue(),
            "paid" => OrdersWithDepositPaid(),
            _ => Db.Orders
        };

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(o => o.OrderId.Contains(term)
                || o.Customer.FullName.Contains(term) || o.Customer.Phone.Contains(term));
        }

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await ToDepositRows(query.AsNoTracking())
            .OrderBy(r => r.OrderDate).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        var vm = new DepositListVm
        {
            Rows = rows, View = view, Q = q,
            DueCount = await OrdersWithDepositDue().CountAsync(),
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Deposits",
                Query = new Dictionary<string, string?> { ["view"] = view, ["q"] = q }
            }
        };
        ViewData["Title"] = "Security deposits";
        ViewData["Subtitle"] = "Record the money for orders whose deposit is still due.";
        return View(vm);
    }

    // ----------------------------------------------------------------- collect
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Collect(string orderId, decimal? amount, string? method, string? returnTo)
    {
        var order = await Db.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId);
        if (order is null) return NotFound();

        if (order.Status == OrderStatus.Cancelled)
            return Fail("This order is cancelled, so no deposit can be collected.", returnTo);

        var paid = await Db.Set<Payment>()
            .Where(p => p.OrderId == orderId && p.PaymentType == "SecurityDeposit")
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;
        var balance = order.DepositPayable - paid;

        if (balance <= 0m)
            return Fail($"Order {orderId} has no deposit due.", returnTo);

        var pay = amount ?? balance;                      // empty box = pay the whole balance
        pay = BillingCalculator.Round(pay);
        if (pay <= 0m)
            return Fail("Enter an amount greater than zero.", returnTo);
        if (pay > balance)
            return Fail($"The amount is more than the balance due ({AdminUi.Money(balance)}).", returnTo);

        var payment = new Payment
        {
            PaymentType = "SecurityDeposit",
            OrderId = orderId,
            Amount = pay,
            Method = CleanMethod(method),
            ReceivedByUserId = CurrentUserId,
            PaidAt = DateTime.UtcNow
        };
        Db.Set<Payment>().Add(payment);
        Audit.Record("Payment.Received", "Order", orderId, $"{AdminUi.Money(pay)} deposit by {payment.Method}");
        await Db.SaveChangesAsync();                       // payment + audit row together

        TempData["Flash"] = $"Deposit of {AdminUi.Money(pay)} recorded for order {orderId}.";
        return RedirectToAction("Receipt", "Payments", new { id = payment.PaymentId });
    }

    private IActionResult Fail(string message, string? returnTo)
    {
        TempData["FlashError"] = message;
        return Url.IsLocalUrl(returnTo) ? LocalRedirect(returnTo!) : RedirectToAction(nameof(Index));
    }
}
