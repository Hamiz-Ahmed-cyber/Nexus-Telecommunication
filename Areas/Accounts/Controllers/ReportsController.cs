using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Accounts.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Accounts.Controllers;

/// <summary>Month summary, the outstanding (unpaid) list, and a CSV export of payments.</summary>
public class ReportsController : AccountsBaseController
{
    public ReportsController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index(string? month)
    {
        await MarkOverdueAsync();

        var thisMonth = new DateOnly(LocalToday().Year, LocalToday().Month, 1);
        var m = ParseMonth(month) ?? thisMonth;
        var start = m.ToDateTime(TimeOnly.MinValue);
        var (fromUtc, toUtc) = UtcRange(start, start.AddMonths(1));

        var payments = await Db.Set<Payment>().AsNoTracking()
            .Where(p => p.PaidAt >= fromUtc && p.PaidAt < toUtc)
            .Select(p => new { p.PaidAt, p.PaymentType, p.Amount, p.Method })
            .ToListAsync();

        var vm = new ReportVm { Month = MonthText(m) };

        // Group by the local (Pakistan) day, not the UTC day.
        vm.Days = payments.GroupBy(p => ToLocal(p.PaidAt).Date).OrderBy(g => g.Key)
            .Select(g => new DayTotalRow
            {
                Day = g.Key, Count = g.Count(),
                Deposits = g.Where(p => p.PaymentType == "SecurityDeposit").Sum(p => p.Amount),
                Bills = g.Where(p => p.PaymentType == "Bill").Sum(p => p.Amount)
            }).ToList();

        vm.Deposits = vm.Days.Sum(d => d.Deposits);
        vm.Bills = vm.Days.Sum(d => d.Bills);
        vm.ByMethod = payments.GroupBy(p => p.Method).OrderByDescending(g => g.Sum(p => p.Amount))
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        vm.InvoiceCount = await Db.Set<Invoice>().CountAsync(i => i.BillingMonth == m);
        vm.Invoiced = await Db.Set<Invoice>().Where(i => i.BillingMonth == m).SumAsync(i => (decimal?)i.TotalAmount) ?? 0m;
        vm.OutstandingNow = await BalanceOfAsync(Db.Set<Invoice>().Where(i => i.Status != InvoiceStatus.Paid));

        ViewData["Title"] = "Reports";
        ViewData["Subtitle"] = "What came in, what was billed, what is still owed.";
        return View(vm);
    }

    public async Task<IActionResult> Outstanding()
    {
        await MarkOverdueAsync();
        var rows = await ToInvoiceRows(Db.Set<Invoice>().AsNoTracking().Where(i => i.Status != InvoiceStatus.Paid))
            .OrderBy(i => i.DueDate).ThenBy(i => i.AccountId).Take(1000).ToListAsync();

        var vm = new OutstandingVm { Rows = rows, Total = rows.Sum(r => r.Balance), PrintedAt = LocalNow() };
        ViewData["Title"] = "Outstanding bills";
        ViewData["Subtitle"] = "Unpaid and overdue invoices, oldest due date first.";
        return View(vm);
    }

    /// <summary>Payments between two local dates as a CSV file that opens in Excel.</summary>
    public async Task<IActionResult> ExportPayments(string? from, string? to)
    {
        var today = LocalNow().Date;
        var f = DateTime.TryParse(from, out var pf) ? pf.Date : new DateTime(today.Year, today.Month, 1);
        var t = DateTime.TryParse(to, out var pt) ? pt.Date : today;
        if (t < f) (f, t) = (t, f);
        if ((t - f).TotalDays > 366) f = t.AddDays(-366);

        var (fromUtc, toUtc) = UtcRange(f, t.AddDays(1));
        var rows = await ToPaymentRows(Db.Set<Payment>().AsNoTracking().Where(p => p.PaidAt >= fromUtc && p.PaidAt < toUtc))
            .OrderBy(p => p.PaidAt).ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("Payment ID,Date (local),Type,Reference,Customer,Amount,Method,Received by");
        foreach (var r in rows)
        {
            var reference = r.OrderId ?? ("Invoice #" + r.InvoiceId);
            sb.AppendLine(string.Join(",",
                r.PaymentId,
                Csv(ToLocal(r.PaidAt).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)),
                Csv(AccUi.TypeLabel(r.Type)), Csv(reference), Csv(r.Customer),
                r.Amount.ToString("0.00", CultureInfo.InvariantCulture), Csv(r.Method), Csv(r.ReceivedBy)));
        }

        var name = $"payments_{f:yyyyMMdd}_{t:yyyyMMdd}.csv";
        var bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv", name);
    }

    /// <summary>Quotes a CSV cell, and stops spreadsheet formulas: a cell starting with = + - @ gets a leading apostrophe.</summary>
    private static string Csv(string? value)
    {
        var v = value ?? "";
        if (v.Length > 0 && "=+-@".Contains(v[0])) v = "'" + v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }
}
