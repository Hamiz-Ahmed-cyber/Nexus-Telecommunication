using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

public class OrdersController : AdminBaseController
{
    private const int PageSize = 15;

    public OrdersController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ---------------------------------------------------------------- list
    public async Task<IActionResult> Index(string? q, string? status, int? typeId,
        DateTime? from, DateTime? to, string sort = "date", bool desc = true, int page = 1)
    {
        var query = Db.Orders.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(o => o.OrderId.Contains(term)
                || o.Customer.FullName.Contains(term) || o.Customer.Phone.Contains(term));
        }
        if (Enum.TryParse<OrderStatus>(status, out var st)) query = query.Where(o => o.Status == st);
        if (typeId.HasValue) query = query.Where(o => o.ConnectionTypeId == typeId.Value);
        if (from.HasValue) query = query.Where(o => o.OrderDate >= from.Value.Date);
        if (to.HasValue) query = query.Where(o => o.OrderDate < to.Value.Date.AddDays(1));

        var total = await query.CountAsync();

        IOrderedQueryable<Order> ordered = sort switch
        {
            "id" => desc ? query.OrderByDescending(o => o.OrderId) : query.OrderBy(o => o.OrderId),
            "customer" => desc ? query.OrderByDescending(o => o.Customer.FullName) : query.OrderBy(o => o.Customer.FullName),
            "status" => desc ? query.OrderByDescending(o => o.Status) : query.OrderBy(o => o.Status),
            "amount" => desc ? query.OrderByDescending(o => o.DepositPayable) : query.OrderBy(o => o.DepositPayable),
            _ => desc ? query.OrderByDescending(o => o.OrderDate) : query.OrderBy(o => o.OrderDate)
        };

        page = Math.Max(1, page);
        var rows = await ordered.Skip((page - 1) * PageSize).Take(PageSize)
            .Select(o => new AdminOrderRow
            {
                OrderId = o.OrderId, CustomerName = o.Customer.FullName, Phone = o.Customer.Phone,
                TypeName = o.ConnectionType.Name, PlanName = o.Plan.PlanName,
                Connections = o.NumberOfConnections, Payable = o.DepositPayable,
                Status = o.Status, OrderDate = o.OrderDate
            }).ToListAsync();

        var types = await Db.Set<ConnectionType>().AsNoTracking().OrderBy(t => t.ConnectionTypeId).ToListAsync();

        var vm = new OrderListVm
        {
            Rows = rows, Q = q, Status = status, TypeId = typeId, From = from, To = to, Sort = sort, Desc = desc,
            Types = types.Select(t => new SelectListItem(t.Name, t.ConnectionTypeId.ToString())).ToList(),
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Orders",
                Query = new Dictionary<string, string?>
                {
                    ["q"] = q, ["status"] = status, ["typeId"] = typeId?.ToString(),
                    ["from"] = from?.ToString("yyyy-MM-dd"), ["to"] = to?.ToString("yyyy-MM-dd"),
                    ["sort"] = sort, ["desc"] = desc.ToString().ToLowerInvariant()
                }
            }
        };
        ViewData["Title"] = "Orders";
        ViewData["Subtitle"] = "Every connection request, from every channel.";
        return View(vm);
    }

    // ------------------------------------------------------------- details
    public async Task<IActionResult> Details(string id)
    {
        var vm = await BuildDetailsAsync(id);
        if (vm is null) return NotFound();
        ViewData["Title"] = "Order " + id;
        ViewData["Subtitle"] = "Details, status history and actions.";
        return View(vm);
    }

    // ------------------------------------------------------- change status
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(string id, OrderStatus newStatus, string? remarks)
    {
        var order = await Db.Orders.FirstOrDefaultAsync(o => o.OrderId == id);
        if (order is null) return NotFound();

        if (order.Status == newStatus)
        {
            TempData["FlashError"] = "The order already has that status.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (newStatus == OrderStatus.Cancelled && string.IsNullOrWhiteSpace(remarks))
        {
            TempData["FlashError"] = "Write a short reason before cancelling an order.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var old = order.Status;
        order.Status = newStatus;

        Db.Set<OrderStatusHistory>().Add(new OrderStatusHistory
        {
            OrderId = order.OrderId,
            OldStatus = old.ToString(),
            NewStatus = newStatus.ToString(),
            ChangedByUserId = CurrentUserId,
            ChangedAt = DateTime.UtcNow,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim()
        });
        Audit.Record("Order.StatusChanged", "Order", order.OrderId, $"{old} -> {newStatus}");

        await Db.SaveChangesAsync();
        TempData["Flash"] = $"Order {id} is now {AdminUi.Label(newStatus)}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // -------------------------------------------------------------- create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = await NewCreateVmAsync(new OrderCreateVm());
        ViewData["Title"] = "New order";
        ViewData["Subtitle"] = "Place an order on behalf of a customer.";
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OrderCreateVm vm)
    {
        if (!ModelState.IsValid)
        {
            await NewCreateVmAsync(vm);
            ViewData["Title"] = "New order";
            return View(vm);
        }

        var plan = await Db.Set<Plan>().Include(p => p.ConnectionType)
            .FirstOrDefaultAsync(p => p.PlanId == vm.PlanId && p.IsActive == true);
        var cust = await Db.Customers.AsNoTracking().Where(c => c.CustomerId == vm.CustomerId)
            .Select(c => new { c.CustomerId, c.CustomerType, c.FullName }).FirstOrDefaultAsync();

        if (plan is null || cust is null)
        {
            ModelState.AddModelError("", "The customer or plan is no longer available.");
            await NewCreateVmAsync(vm);
            ViewData["Title"] = "New order";
            return View(vm);
        }

        var corporate = string.Equals(Convert.ToString(cust.CustomerType), "Corporate", StringComparison.OrdinalIgnoreCase);
        var (gross, percent, payable) = AdminOrderIds.Deposit(plan.ConnectionType.SecurityDeposit, vm.Connections, corporate);
        var orderId = await AdminOrderIds.NextOrderIdAsync(Db, Convert.ToString(plan.ConnectionType.Code) ?? "");

        Db.Orders.Add(new Order
        {
            OrderId = orderId,
            CustomerId = cust.CustomerId,
            ConnectionTypeId = plan.ConnectionTypeId,
            PlanId = plan.PlanId,
            InstallationAddress = vm.InstallationAddress.Trim(),
            NumberOfConnections = vm.Connections,
            SecurityDeposit = gross,
            DiscountPercent = percent,
            DepositPayable = payable,
            Status = OrderStatus.Pending,
            OrderDate = DateTime.UtcNow
        });
        Db.Set<OrderStatusHistory>().Add(new OrderStatusHistory
        {
            OrderId = orderId,
            NewStatus = nameof(OrderStatus.Pending),
            ChangedByUserId = CurrentUserId,
            ChangedAt = DateTime.UtcNow,
            Remarks = string.IsNullOrWhiteSpace(vm.Remarks) ? "Created by admin" : vm.Remarks.Trim()
        });
        Audit.Record("Order.Created", "Order", orderId, $"for {cust.FullName}, {vm.Connections} connection(s)");

        await Db.SaveChangesAsync();
        TempData["Flash"] = $"Order {orderId} created. Deposit payable {AdminUi.Money(payable)}.";
        return RedirectToAction(nameof(Details), new { id = orderId });
    }

    // -------------------------------------------------------------- delete
    // Cancelling is the normal way to "archive" an order: it stays in the books.
    // Hard delete exists only for CANCELLED orders that never became a connection.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var order = await Db.Orders.FirstOrDefaultAsync(o => o.OrderId == id);
        if (order is null) return NotFound();

        var hasAccounts = await Db.Set<Connection>().AnyAsync(c => c.OrderId == id);
        if (order.Status != OrderStatus.Cancelled || hasAccounts)
        {
            TempData["FlashError"] = "Only a cancelled order with no connection can be deleted.";
            return RedirectToAction(nameof(Details), new { id });
        }

        Db.Set<OrderStatusHistory>().RemoveRange(Db.Set<OrderStatusHistory>().Where(h => h.OrderId == id));
        Db.Set<FeasibilityCheck>().RemoveRange(Db.Set<FeasibilityCheck>().Where(f => f.OrderId == id));
        Db.Orders.Remove(order);
        Audit.Record("Order.Deleted", "Order", id, "Deleted cancelled order");

        await Db.SaveChangesAsync();
        TempData["Flash"] = $"Order {id} was deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------------------- helpers
    private async Task<OrderCreateVm> NewCreateVmAsync(OrderCreateVm vm)
    {
        var customers = await Db.Customers.AsNoTracking().OrderBy(c => c.FullName)
            .Select(c => new { c.CustomerId, c.FullName, c.Phone }).ToListAsync();
        vm.Customers = customers
            .Select(c => new SelectListItem($"{c.FullName} ({c.Phone})", c.CustomerId.ToString())).ToList();

        var plans = await Db.Set<Plan>().AsNoTracking().Where(p => p.IsActive == true)
            .OrderBy(p => p.ConnectionTypeId).ThenBy(p => p.PlanName)
            .Select(p => new { p.PlanId, p.PlanName, Type = p.ConnectionType.Name }).ToListAsync();
        vm.Plans = plans.Select(p => new SelectListItem($"{p.Type}: {p.PlanName}", p.PlanId.ToString())).ToList();
        return vm;
    }

    private async Task<OrderDetailsVm?> BuildDetailsAsync(string id)
    {
        var o = await Db.Orders.AsNoTracking().Where(x => x.OrderId == id)
            .Select(x => new OrderDetailsVm
            {
                OrderId = x.OrderId, Status = x.Status, OrderDate = x.OrderDate,
                CustomerId = x.CustomerId, CustomerName = x.Customer.FullName,
                CustomerPhone = x.Customer.Phone, CustomerUserId = x.Customer.UserId,
                TypeName = x.ConnectionType.Name, PlanName = x.Plan.PlanName,
                InstallationAddress = x.InstallationAddress, Connections = x.NumberOfConnections,
                SecurityDeposit = x.SecurityDeposit, DiscountPercent = x.DiscountPercent,
                DepositPayable = x.DepositPayable
            }).FirstOrDefaultAsync();
        if (o is null) return null;

        var history = await Db.Set<OrderStatusHistory>().AsNoTracking()
            .Where(h => h.OrderId == id).OrderBy(h => h.ChangedAt).ToListAsync();
        var userIds = history.Select(h => h.ChangedByUserId).Distinct().ToList();
        var names = await Db.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId, u => u.Username);
        o.History = history.Select(h => new HistoryRow(h.ChangedAt,
            Convert.ToString(h.OldStatus), Convert.ToString(h.NewStatus) ?? "",
            names.TryGetValue(h.ChangedByUserId, out var n) ? n : "unknown", h.Remarks)).ToList();

        o.Accounts = (await Db.Set<Connection>().AsNoTracking().Where(c => c.OrderId == id)
            .Select(c => new { c.AccountId, c.Status }).ToListAsync())
            .Select(c => new OrderConnectionRow(c.AccountId, c.Status.ToString())).ToList();

        o.Feasibility = (await Db.Set<FeasibilityCheck>().AsNoTracking().Where(f => f.OrderId == id)
            .OrderBy(f => f.CheckedAt).ToListAsync())
            .Select(f => new FeasibilityRow(f.CheckedAt, f.DistanceKm, f.ServerAvailable, f.IsFeasible, f.Remarks)).ToList();

        o.CanDelete = o.Status == OrderStatus.Cancelled && o.Accounts.Count == 0;
        o.StatusChoices = Enum.GetValues<OrderStatus>()
            .Select(s => new SelectListItem(AdminUi.Label(s), s.ToString())).ToList();
        return o;
    }
}
