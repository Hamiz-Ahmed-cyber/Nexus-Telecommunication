using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Accounts.ViewModels;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Accounts.Controllers;

/// <summary>Look up a customer and see everything money-related about them in one place.</summary>
public class CustomersController : AccountsBaseController
{
    private const int PageSize = 15;

    public CustomersController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index(string? q, bool owing = false, int page = 1)
    {
        await MarkOverdueAsync();

        var query = Db.Customers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.FullName.Contains(term) || c.Phone.Contains(term)
                || (c.CompanyName != null && c.CompanyName.Contains(term))
                || Db.Set<Connection>().Any(x => x.CustomerId == c.CustomerId && x.AccountId.Contains(term)));
        }
        if (owing)
            query = query.Where(c => Db.Set<Invoice>().Any(i => i.Account.CustomerId == c.CustomerId
                && i.Status != InvoiceStatus.Paid));

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var list = await query.OrderBy(c => c.FullName).Skip((page - 1) * PageSize).Take(PageSize)
            .Select(c => new
            {
                c.CustomerId, c.FullName, c.Phone, c.CustomerType,
                Connections = Db.Set<Connection>().Count(x => x.CustomerId == c.CustomerId)
            }).ToListAsync();

        var rows = new List<AccCustomerRow>();
        foreach (var c in list)
        {
            rows.Add(new AccCustomerRow
            {
                CustomerId = c.CustomerId, FullName = c.FullName, Phone = c.Phone,
                Type = Convert.ToString(c.CustomerType) ?? "", Connections = c.Connections,
                Outstanding = await BalanceOfAsync(Db.Set<Invoice>()
                    .Where(i => i.Account.CustomerId == c.CustomerId && i.Status != InvoiceStatus.Paid))
            });
        }

        var vm = new AccCustomerListVm
        {
            Rows = rows, Q = q, OnlyOwing = owing,
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Customers",
                Query = new Dictionary<string, string?> { ["q"] = q, ["owing"] = owing ? "true" : null }
            }
        };
        ViewData["Title"] = "Customers";
        ViewData["Subtitle"] = "Find a customer by name, phone, company or Account ID.";
        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        await MarkOverdueAsync();

        var c = await Db.Customers.AsNoTracking().Where(x => x.CustomerId == id)
            .Select(x => new AccCustomerDetailsVm
            {
                CustomerId = x.CustomerId, FullName = x.FullName, Company = x.CompanyName,
                Phone = x.Phone, Email = x.Email, Address = x.Address, City = x.City.CityName
            }).FirstOrDefaultAsync();
        if (c is null) return NotFound();

        var raw = await Db.Customers.AsNoTracking().Where(x => x.CustomerId == id)
            .Select(x => x.CustomerType).FirstAsync();
        c.Type = Convert.ToString(raw) ?? "";

        c.ActiveConnections = await Db.Set<Connection>()
            .CountAsync(x => x.CustomerId == id && x.Status == ConnectionStatus.Active);

        var invoices = Db.Set<Invoice>().Where(i => i.Account.CustomerId == id);
        c.Invoices = await ToInvoiceRows(invoices.AsNoTracking())
            .OrderByDescending(i => i.BillingMonth).Take(50).ToListAsync();
        c.Outstanding = await BalanceOfAsync(invoices.Where(i => i.Status != InvoiceStatus.Paid));

        c.Deposits = await ToDepositRows(Db.Orders.AsNoTracking().Where(o => o.CustomerId == id))
            .OrderByDescending(o => o.OrderDate).ToListAsync();

        c.Payments = await ToPaymentRows(Db.Set<Payment>().AsNoTracking().Where(p =>
                Db.Orders.Any(o => o.OrderId == p.OrderId && o.CustomerId == id)
                || Db.Set<Invoice>().Any(i => i.InvoiceId == p.InvoiceId && i.Account.CustomerId == id)))
            .OrderByDescending(p => p.PaidAt).Take(50).ToListAsync();

        ViewData["Title"] = c.FullName;
        ViewData["Subtitle"] = "Deposits, bills and payments.";
        return View(c);
    }
}
