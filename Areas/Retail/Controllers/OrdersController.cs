using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Areas.Retail.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Retail.Controllers;

public class OrdersController : RetailBaseController
{
    private const int PageSize = 15;
    private static readonly string[] PaymentMethods = { "Cash", "Card", "Bank transfer" };

    public OrdersController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ---------------------------------------------------------------- list
    public async Task<IActionResult> Index(string? q, string? status, string scope = "outlet", int page = 1)
    {
        var query = Db.Orders.AsNoTracking().AsQueryable();
        var me = Staff.EmployeeId;
        var outletId = Staff.OutletId;

        query = scope switch
        {
            "mine" => query.Where(o => o.PlacedByEmployeeId == me),
            "online" => query.Where(o => o.OutletId == null),
            "all" => query,
            _ => query.Where(o => o.OutletId == outletId)
        };

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(o => o.OrderId.Contains(term)
                || o.Customer.FullName.Contains(term) || o.Customer.Phone.Contains(term));
        }
        if (Enum.TryParse<OrderStatus>(status, out var st)) query = query.Where(o => o.Status == st);

        var total = await query.CountAsync();
        page = Math.Max(1, page);

        var rows = await ToRows(query).OrderByDescending(r => r.OrderDate)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

        var vm = new RetailOrderListVm
        {
            Rows = rows, Q = q, Status = status, Scope = scope,
            Pager = new PagerVm
            {
                Page = page, PageSize = PageSize, Total = total, Controller = "Orders",
                Query = new Dictionary<string, string?> { ["q"] = q, ["status"] = status, ["scope"] = scope }
            }
        };
        ViewData["Title"] = "Orders";
        ViewData["Subtitle"] = "Track orders, collect deposits, print receipts.";
        return View(vm);
    }

    // -------------------------------------------------------------- create
    [HttpGet]
    public async Task<IActionResult> Create(int? customerId)
    {
        var vm = new RetailOrderCreateVm { CustomerId = customerId };
        await FillOptionsAsync(vm);
        if (customerId is not null)
            vm.InstallationAddress = vm.Customers.FirstOrDefault(c => c.Id == customerId)?.Address ?? "";
        SetCreateTitles();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RetailOrderCreateVm vm)
    {
        vm.InstallationAddress = (vm.InstallationAddress ?? "").Trim();

        if (Staff.OutletId is null)
            ModelState.AddModelError("", "Your account has no outlet yet. Ask the admin to assign one before placing orders.");
        if (!PaymentMethods.Contains(vm.PaymentMethod)) vm.PaymentMethod = "Cash";

        if (!ModelState.IsValid) return await ReShowAsync(vm);

        var plan = await Db.Set<Plan>().Include(p => p.ConnectionType)
            .FirstOrDefaultAsync(p => p.PlanId == vm.PlanId && p.IsActive == true);
        var cust = await Db.Customers.AsNoTracking().Where(c => c.CustomerId == vm.CustomerId)
            .Select(c => new { c.CustomerId, c.CustomerType, c.FullName }).FirstOrDefaultAsync();

        if (plan is null || cust is null)
        {
            ModelState.AddModelError("", "The customer or plan is no longer available. Choose again.");
            return await ReShowAsync(vm);
        }

        var corporate = string.Equals(Convert.ToString(cust.CustomerType), "Corporate", StringComparison.OrdinalIgnoreCase);
        var (gross, percent, payable) = AdminOrderIds.Deposit(plan.ConnectionType.SecurityDeposit, vm.Connections, corporate);
        var orderId = await AdminOrderIds.NextOrderIdAsync(Db, Convert.ToString(plan.ConnectionType.Code) ?? "");
        var now = DateTime.UtcNow;

        Db.Orders.Add(new Order
        {
            OrderId = orderId,
            CustomerId = cust.CustomerId,
            ConnectionTypeId = plan.ConnectionTypeId,
            PlanId = plan.PlanId,
            OutletId = Staff.OutletId,
            PlacedByEmployeeId = Staff.EmployeeId,
            InstallationAddress = vm.InstallationAddress,
            NumberOfConnections = vm.Connections,
            SecurityDeposit = gross,
            DiscountPercent = percent,
            DepositPayable = payable,
            Status = OrderStatus.Pending,
            OrderDate = now
        });
        Db.Set<OrderStatusHistory>().Add(new OrderStatusHistory
        {
            OrderId = orderId,
            NewStatus = nameof(OrderStatus.Pending),
            ChangedByUserId = CurrentUserId,
            ChangedAt = now,
            Remarks = "Order placed at counter"
        });
        Audit.Record("Order.Created", "Order", orderId, $"counter order for {cust.FullName}, {vm.Connections} connection(s)");

        var collected = false;
        if (vm.CollectNow && payable > 0)
        {
            AddDepositPayment(orderId, payable, vm.PaymentMethod, now);
            Audit.Record("Payment.Received", "Order", orderId, $"{AdminUi.Money(payable)} deposit by {vm.PaymentMethod}");
            collected = true;
        }

        // One SaveChanges: the order, its history row, the payment and the audit rows all succeed or all fail.
        await Db.SaveChangesAsync();

        TempData["Flash"] = collected
            ? $"Order {orderId} placed. Deposit of {AdminUi.Money(payable)} collected."
            : payable > 0
                ? $"Order {orderId} placed. Deposit due: {AdminUi.Money(payable)}."
                : $"Order {orderId} placed. No deposit is due (full corporate discount).";
        return RedirectToAction(nameof(Details), new { id = orderId });
    }

    // ------------------------------------------------------------- details
    public async Task<IActionResult> Details(string id)
    {
        var vm = await BuildDetailsAsync(id);
        if (vm is null) return NotFound();
        ViewData["Title"] = "Order " + id;
        ViewData["Subtitle"] = "Status, deposit and history.";
        return View(vm);
    }

    // ------------------------------------------------------ collect deposit
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CollectDeposit(string id, string method)
    {
        var order = await Db.Orders.FirstOrDefaultAsync(o => o.OrderId == id);
        if (order is null) return NotFound();

        if (order.Status == OrderStatus.Cancelled)
        {
            TempData["FlashError"] = "This order is cancelled, so no deposit can be collected.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var paid = await PaidAsync(id);
        var due = order.DepositPayable - paid;
        if (due <= 0)
        {
            TempData["FlashError"] = "Nothing is due on this order.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!PaymentMethods.Contains(method)) method = "Cash";
        AddDepositPayment(id, due, method, DateTime.UtcNow);
        Audit.Record("Payment.Received", "Order", id, $"{AdminUi.Money(due)} deposit by {method}");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Collected {AdminUi.Money(due)} by {method}.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // -------------------------------------------------------------- cancel
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(string id, string? reason)
    {
        var order = await Db.Orders.FirstOrDefaultAsync(o => o.OrderId == id);
        if (order is null) return NotFound();

        // Counter staff may only cancel an order nobody has started working on.
        if (order.Status != OrderStatus.Pending)
        {
            TempData["FlashError"] = "Only a pending order can be cancelled at the counter. Ask the admin for later stages.";
            return RedirectToAction(nameof(Details), new { id });
        }
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["FlashError"] = "Write a short reason before cancelling.";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.Status = OrderStatus.Cancelled;
        Db.Set<OrderStatusHistory>().Add(new OrderStatusHistory
        {
            OrderId = id,
            OldStatus = nameof(OrderStatus.Pending),
            NewStatus = nameof(OrderStatus.Cancelled),
            ChangedByUserId = CurrentUserId,
            ChangedAt = DateTime.UtcNow,
            Remarks = reason.Trim()
        });
        Audit.Record("Order.Cancelled", "Order", id, reason.Trim());
        await Db.SaveChangesAsync();

        var paid = await PaidAsync(id);
        TempData["Flash"] = paid > 0
            ? $"Order {id} cancelled. A deposit of {AdminUi.Money(paid)} was collected: refund it to the customer."
            : $"Order {id} cancelled.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // ------------------------------------------------------------- receipt
    public async Task<IActionResult> Receipt(string id)
    {
        var vm = await BuildDetailsAsync(id);
        if (vm is null) return NotFound();
        return View(vm);
    }

    // ------------------------------------------------------------- helpers
    private void AddDepositPayment(string orderId, decimal amount, string method, DateTime when) =>
        Db.Set<Payment>().Add(new Payment
        {
            PaymentType = "SecurityDeposit",
            OrderId = orderId,
            Amount = amount,
            Method = method,
            ReceivedByUserId = CurrentUserId,
            PaidAt = when
        });

    private async Task<decimal> PaidAsync(string orderId) =>
        await Db.Set<Payment>().Where(p => p.OrderId == orderId && p.PaymentType == "SecurityDeposit")
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

    private async Task<IActionResult> ReShowAsync(RetailOrderCreateVm vm)
    {
        await FillOptionsAsync(vm);
        SetCreateTitles();
        return View(vm);
    }

    private void SetCreateTitles()
    {
        ViewData["Title"] = "New order";
        ViewData["Subtitle"] = "Pick the customer and plan. The deposit is worked out for you.";
    }

    private async Task FillOptionsAsync(RetailOrderCreateVm vm)
    {
        vm.OutletName = Staff.OutletName;

        var customers = await Db.Customers.AsNoTracking().OrderBy(c => c.FullName).Take(1000)
            .Select(c => new { c.CustomerId, c.FullName, c.Phone, c.CustomerType, c.Address }).ToListAsync();
        vm.Customers = customers.Select(c => new CustomerOption(c.CustomerId,
            $"{c.FullName} ({c.Phone})",
            string.Equals(Convert.ToString(c.CustomerType), "Corporate", StringComparison.OrdinalIgnoreCase),
            c.Address)).ToList();

        var types = await Db.Set<ConnectionType>().AsNoTracking().OrderBy(t => t.ConnectionTypeId).ToListAsync();
        vm.Types = types.Select(t => new TypeOption(t.ConnectionTypeId, t.Name, t.SecurityDeposit)).ToList();

        var plans = await Db.Set<Plan>().AsNoTracking().Where(p => p.IsActive == true)
            .OrderBy(p => p.ConnectionTypeId).ThenBy(p => p.PlanName).ToListAsync();
        vm.Plans = plans.Select(p => new PlanOption(p.PlanId, p.ConnectionTypeId, p.PlanName,
            RetailUi.PlanRate(Convert.ToString(p.BillingMode) ?? "", p.BaseRate))).ToList();
    }

    private async Task<RetailOrderDetailsVm?> BuildDetailsAsync(string id)
    {
        var vm = await Db.Orders.AsNoTracking().Where(o => o.OrderId == id)
            .Select(o => new RetailOrderDetailsVm
            {
                OrderId = o.OrderId, Status = o.Status, OrderDate = o.OrderDate,
                CustomerId = o.CustomerId, CustomerName = o.Customer.FullName, CustomerPhone = o.Customer.Phone,
                TypeName = o.ConnectionType.Name, PlanName = o.Plan.PlanName,
                InstallationAddress = o.InstallationAddress, Connections = o.NumberOfConnections,
                SecurityDeposit = o.SecurityDeposit, DiscountPercent = o.DiscountPercent,
                DepositPayable = o.DepositPayable,
                OutletName = o.Outlet == null ? null : o.Outlet.Name,
                OutletAddress = o.Outlet == null ? null : o.Outlet.Address,
                PlacedBy = o.PlacedByEmployee == null ? null : o.PlacedByEmployee.FullName
            }).FirstOrDefaultAsync();
        if (vm is null) return null;

        var payments = await Db.Set<Payment>().AsNoTracking()
            .Where(p => p.OrderId == id && p.PaymentType == "SecurityDeposit")
            .OrderBy(p => p.PaidAt).ToListAsync();
        var history = await Db.Set<OrderStatusHistory>().AsNoTracking()
            .Where(h => h.OrderId == id).OrderBy(h => h.ChangedAt).ToListAsync();

        var userIds = payments.Select(p => p.ReceivedByUserId)
            .Concat(history.Select(h => h.ChangedByUserId)).Distinct().ToList();
        var names = await Db.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId, u => u.Username);
        string Who(int uid) => names.TryGetValue(uid, out var n) ? n : "unknown";

        vm.Payments = payments.Select(p => new PaymentRow(p.PaymentId, p.PaidAt, p.Amount,
            Convert.ToString(p.Method) ?? "", Who(p.ReceivedByUserId))).ToList();
        vm.History = history.Select(h => new HistoryRow(h.ChangedAt,
            Convert.ToString(h.OldStatus), Convert.ToString(h.NewStatus) ?? "", Who(h.ChangedByUserId), h.Remarks)).ToList();
        vm.Paid = payments.Sum(p => p.Amount);

        vm.CanCollect = vm.Status != OrderStatus.Cancelled && vm.Balance > 0;
        vm.CanCancel = vm.Status == OrderStatus.Pending;
        return vm;
    }
}
