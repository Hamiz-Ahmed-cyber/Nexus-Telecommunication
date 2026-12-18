using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Accounts.ViewModels;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Accounts.Controllers;

/// <summary>Monthly bills: generate them, list them, open one, and take payment against it.</summary>
public class InvoicesController : AccountsBaseController
{
    private const int PageSize = 15;

    public InvoicesController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ----------------------------------------------------------------- list
    public async Task<IActionResult> Index(string? q, string? status, string? month, int page = 1)
    {
        await MarkOverdueAsync();

        var query = Db.Set<Invoice>().AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            var asNumber = int.TryParse(term.TrimStart('#'), out var invNo) ? invNo : -1;   // "#42" finds invoice 42
            query = query.Where(i => i.InvoiceId == asNumber
                || i.AccountId.Contains(term)
                || i.Account.Customer.FullName.Contains(term)
                || i.Account.Customer.Phone.Contains(term));
        }
        if (Enum.TryParse<InvoiceStatus>(status, out var st)) query = query.Where(i => i.Status == st);
        if (ParseMonth(month) is DateOnly m) query = query.Where(i => i.BillingMonth == m);

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await ToInvoiceRows(query).OrderByDescending(i => i.BillingMonth).ThenBy(i => i.AccountId)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        var vm = new InvoiceListVm
        {
            Rows = rows, Q = q, Status = status, Month = month,
            PageBalance = rows.Sum(r => r.Balance),
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Invoices",
                Query = new Dictionary<string, string?> { ["q"] = q, ["status"] = status, ["month"] = month }
            }
        };
        ViewData["Title"] = "Invoices";
        ViewData["Subtitle"] = "Every bill, with what has been paid and what is left.";
        return View(vm);
    }

    // ----------------------------------------------------------------- details
    public async Task<IActionResult> Details(int id)
    {
        await MarkOverdueAsync();
        var vm = await BuildDetailsAsync(id);
        if (vm is null) return NotFound();
        ViewData["Title"] = "Invoice #" + id;
        ViewData["Subtitle"] = vm.CustomerName + " - " + AccUi.Month(vm.BillingMonth);
        return View(vm);
    }

    /// <summary>A clean, printable copy of the bill (no menus).</summary>
    public async Task<IActionResult> Print(int id)
    {
        var vm = await BuildDetailsAsync(id);
        return vm is null ? NotFound() : View(vm);
    }

    // ----------------------------------------------------------------- pay
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(int id, decimal? amount, string? method)
    {
        var inv = await Db.Set<Invoice>().FirstOrDefaultAsync(i => i.InvoiceId == id);
        if (inv is null) return NotFound();

        var paid = await Db.Set<Payment>().Where(p => p.InvoiceId == id).SumAsync(p => (decimal?)p.Amount) ?? 0m;
        var balance = inv.TotalAmount - paid;

        if (inv.Status == InvoiceStatus.Paid || balance <= 0m)
            return Back(id, error: "This invoice is already paid.");

        var pay = BillingCalculator.Round(amount ?? balance);   // empty box = pay the whole balance
        if (pay <= 0m) return Back(id, error: "Enter an amount greater than zero.");
        if (pay > balance) return Back(id, error: $"The amount is more than the balance due ({AdminUi.Money(balance)}).");

        var payment = new Payment
        {
            PaymentType = "Bill",
            InvoiceId = id,
            Amount = pay,
            Method = CleanMethod(method),
            ReceivedByUserId = CurrentUserId,
            PaidAt = DateTime.UtcNow
        };
        Db.Set<Payment>().Add(payment);

        var fullyPaid = paid + pay >= inv.TotalAmount;
        inv.Status = fullyPaid ? InvoiceStatus.Paid
                   : inv.DueDate < LocalToday() ? InvoiceStatus.Overdue : InvoiceStatus.Unpaid;

        Audit.Record("Payment.Received", "Invoice", id.ToString(),
            $"{AdminUi.Money(pay)} by {payment.Method}" + (fullyPaid ? ", invoice paid in full" : ""));
        await Db.SaveChangesAsync();                       // payment + status + audit row together

        TempData["Flash"] = fullyPaid
            ? $"Payment of {AdminUi.Money(pay)} recorded. Invoice #{id} is paid in full."
            : $"Payment of {AdminUi.Money(pay)} recorded. {AdminUi.Money(balance - pay)} is still due.";
        return RedirectToAction("Receipt", "Payments", new { id = payment.PaymentId });
    }

    // ----------------------------------------------------------------- generate
    [HttpGet]
    public async Task<IActionResult> Generate(string? month)
    {
        var maxMonth = new DateOnly(LocalToday().Year, LocalToday().Month, 1);
        var chosen = ParseMonth(month) ?? maxMonth;
        if (chosen > maxMonth) chosen = maxMonth;

        var vm = new GenerateVm
        {
            Month = MonthText(chosen),
            MaxMonth = MonthText(maxMonth),
            EligibleNow = (await EligibleConnectionsAsync(chosen)).Count
        };

        var runs = await Db.Set<Invoice>().AsNoTracking()
            .GroupBy(i => i.BillingMonth)
            .Select(g => new { Month = g.Key, Count = g.Count(), Total = g.Sum(i => i.TotalAmount) })
            .OrderByDescending(g => g.Month).Take(12).ToListAsync();
        vm.Runs = runs.Select(r => new BillingRunRow { Month = r.Month, Invoices = r.Count, Total = r.Total }).ToList();

        ViewData["Title"] = "Generate invoices";
        ViewData["Subtitle"] = "One bill per active connection for the month you choose.";
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken, ActionName("Generate")]
    public async Task<IActionResult> GenerateConfirmed(string month)
    {
        var first = ParseMonth(month);
        var thisMonth = new DateOnly(LocalToday().Year, LocalToday().Month, 1);
        if (first is null || first > thisMonth)
        {
            TempData["FlashError"] = "Choose a month that is not in the future.";
            return RedirectToAction(nameof(Generate));
        }
        var m = first.Value;

        var conns = await EligibleConnectionsAsync(m);
        if (conns.Count == 0)
        {
            TempData["FlashError"] = $"Nothing to bill for {AccUi.Month(m)}: every active connection already has its invoice.";
            return RedirectToAction(nameof(Generate), new { month = MonthText(m) });
        }

        var plans = await Db.Set<Plan>().AsNoTracking().ToDictionaryAsync(p => p.PlanId);
        var equipCharge = await Db.Set<Equipment>().AsNoTracking()
            .ToDictionaryAsync(e => e.EquipmentId, e => e.MonthlyCharge);
        var usage = await Db.Set<UsageRecord>().AsNoTracking().Where(u => u.UsageMonth == m)
            .ToDictionaryAsync(u => u.AccountId);

        int created = 0, noUsage = 0, nothing = 0;
        decimal sum = 0m;
        var due = m.AddMonths(1).AddDays(14);              // the 15th of the following month

        foreach (var c in conns)
        {
            if (!plans.TryGetValue(c.PlanId, out var plan)) { nothing++; continue; }

            usage.TryGetValue(c.AccountId, out var u);
            if (plan.BillingMode == "Hourly" && u is null) { noUsage++; continue; }   // enter usage first

            var equip = c.EquipmentId is int eid && equipCharge.TryGetValue(eid, out var ec) ? ec : 0m;
            var charge = BillingCalculator.Compute(plan.BillingMode, plan.BaseRate, plan.LocalCallRate, plan.StdCallRate,
                m.Month, u?.HoursUsed ?? 0m, u?.LocalMinutes ?? 0, u?.StdMinutes ?? 0, equip);

            if (charge.Subtotal <= 0m) { nothing++; continue; }

            Db.Set<Invoice>().Add(new Invoice
            {
                AccountId = c.AccountId,
                BillingMonth = m,
                PlanCharge = charge.Plan,
                UsageCharge = charge.Usage,
                EquipmentCharge = charge.Equipment,
                Subtotal = charge.Subtotal,
                TaxRate = BillingCalculator.TaxRate,
                TaxAmount = charge.Tax,
                TotalAmount = charge.Total,
                Status = due < LocalToday() ? InvoiceStatus.Overdue : InvoiceStatus.Unpaid,
                DueDate = due,
                GeneratedAt = DateTime.UtcNow
            });
            created++;
            sum += charge.Total;
        }

        if (created > 0)
            Audit.Record("Invoices.Generated", "Billing", MonthText(m), $"{created} invoices, {AdminUi.Money(sum)}");

        try
        {
            await Db.SaveChangesAsync();                   // all invoices and the audit row, or none
        }
        catch (DbUpdateException)
        {
            // Another officer generated the same month at the same moment (unique AccountId + month).
            TempData["FlashError"] = "Some invoices for this month were created by someone else just now. Open the list to check, then run again if needed.";
            return RedirectToAction(nameof(Generate), new { month = MonthText(m) });
        }

        var note = $"{created} invoice(s) created for {AccUi.Month(m)}, total {AdminUi.Money(sum)}.";
        if (noUsage > 0) note += $" {noUsage} hourly connection(s) skipped: enter their usage first.";
        if (nothing > 0) note += $" {nothing} skipped: nothing to charge this month.";
        TempData["Flash"] = note;
        return RedirectToAction(nameof(Index), new { month = MonthText(m) });
    }

    // ----------------------------------------------------------------- helpers

    private record Eligible(string AccountId, int PlanId, int? EquipmentId);

    /// <summary>Active connections that were switched on before the month ended and have no invoice for it yet.</summary>
    private async Task<List<Eligible>> EligibleConnectionsAsync(DateOnly first)
    {
        var start = first.ToDateTime(TimeOnly.MinValue);
        var (_, endUtc) = UtcRange(start, start.AddMonths(1));
        return await Db.Set<Connection>().AsNoTracking()
            .Where(c => c.Status == ConnectionStatus.Active && c.ActivatedAt < endUtc)
            .Where(c => !Db.Set<Invoice>().Any(i => i.AccountId == c.AccountId && i.BillingMonth == first))
            .OrderBy(c => c.AccountId)
            .Select(c => new Eligible(c.AccountId, c.PlanId, c.EquipmentId))
            .ToListAsync();
    }

    private IActionResult Back(int id, string error)
    {
        TempData["FlashError"] = error;
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<InvoiceDetailsVm?> BuildDetailsAsync(int id)
    {
        var inv = await Db.Set<Invoice>().AsNoTracking().Where(i => i.InvoiceId == id)
            .Select(i => new InvoiceDetailsVm
            {
                InvoiceId = i.InvoiceId,
                AccountId = i.AccountId,
                CustomerId = i.Account.CustomerId,
                CustomerName = i.Account.Customer.FullName,
                Phone = i.Account.Customer.Phone,
                Address = i.Account.Customer.Address,
                PlanName = i.Account.Plan.PlanName,
                BillingMode = i.Account.Plan.BillingMode,
                BillingMonth = i.BillingMonth,
                DueDate = i.DueDate,
                GeneratedAt = i.GeneratedAt,
                PlanCharge = i.PlanCharge,
                UsageCharge = i.UsageCharge,
                EquipmentCharge = i.EquipmentCharge,
                Subtotal = i.Subtotal,
                TaxRate = i.TaxRate,
                TaxAmount = i.TaxAmount,
                Total = i.TotalAmount,
                Status = i.Status
            }).FirstOrDefaultAsync();
        if (inv is null) return null;

        inv.Payments = await ToPaymentRows(Db.Set<Payment>().AsNoTracking().Where(p => p.InvoiceId == id))
            .OrderBy(p => p.PaidAt).ToListAsync();
        inv.Paid = inv.Payments.Sum(p => p.Amount);
        return inv;
    }
}
