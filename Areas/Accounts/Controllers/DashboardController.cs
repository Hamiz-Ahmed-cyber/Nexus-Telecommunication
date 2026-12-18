using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Accounts.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Accounts.Controllers;

public class DashboardController : AccountsBaseController
{
    public DashboardController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index()
    {
        await MarkOverdueAsync();

        var now = LocalNow();
        var (dayFrom, dayTo) = UtcRange(now.Date, now.Date.AddDays(1));
        var monthStart = new DateTime(now.Year, now.Month, 1);
        var (monthFrom, monthTo) = UtcRange(monthStart, monthStart.AddMonths(1));
        var firstOfMonth = new DateOnly(now.Year, now.Month, 1);

        var vm = new AccDashboardVm();

        vm.CollectedToday = await Db.Set<Payment>()
            .Where(p => p.PaidAt >= dayFrom && p.PaidAt < dayTo).SumAsync(p => (decimal?)p.Amount) ?? 0m;
        vm.CollectedMonth = await Db.Set<Payment>()
            .Where(p => p.PaidAt >= monthFrom && p.PaidAt < monthTo).SumAsync(p => (decimal?)p.Amount) ?? 0m;

        vm.Outstanding = await BalanceOfAsync(Db.Set<Invoice>().Where(i => i.Status != InvoiceStatus.Paid));

        var overdue = Db.Set<Invoice>().Where(i => i.Status == InvoiceStatus.Overdue);
        vm.OverdueCount = await overdue.CountAsync();
        vm.OverdueAmount = await BalanceOfAsync(overdue);

        var due = OrdersWithDepositDue();
        vm.DepositsDue = await due.CountAsync();
        var payable = await due.SumAsync(o => (decimal?)o.DepositPayable) ?? 0m;
        var paidOnDue = await Db.Set<Payment>()
            .Where(p => p.PaymentType == "SecurityDeposit" && due.Any(o => o.OrderId == p.OrderId))
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;
        vm.DepositsDueAmount = Math.Max(0m, payable - paidOnDue);

        vm.InvoicesThisMonth = await Db.Set<Invoice>().CountAsync(i => i.BillingMonth == firstOfMonth);
        vm.ConnectionsNotBilled = await Db.Set<Connection>().CountAsync(c =>
            c.Status == ConnectionStatus.Active && c.ActivatedAt < monthTo
            && !Db.Set<Invoice>().Any(i => i.AccountId == c.AccountId && i.BillingMonth == firstOfMonth));

        vm.RecentPayments = await ToPaymentRows(Db.Set<Payment>().AsNoTracking())
            .OrderByDescending(p => p.PaidAt).Take(8).ToListAsync();

        vm.OverdueInvoices = await ToInvoiceRows(overdue.AsNoTracking())
            .OrderBy(i => i.DueDate).Take(8).ToListAsync();

        ViewData["Title"] = "Accounts dashboard";
        ViewData["Subtitle"] = "Money in, money owed, and what to bill next.";
        return View(vm);
    }
}
