using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Technical.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Technical.Controllers;

/// <summary>
/// Provisioning turns a feasible order into real connections: one Account ID per connection,
/// optional equipment taken from stock, order status Provisioning. Connections start Inactive
/// and go live in the Connections screen once the installation is done.
/// </summary>
public class ProvisioningController : TechnicalBaseController
{
    public ProvisioningController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    // ------------------------------------------------------------ form
    [HttpGet]
    public async Task<IActionResult> Create(string orderId)
    {
        var vm = await BuildFormAsync(orderId, new ProvisionFormVm { OrderId = orderId });
        if (vm is null) return NotFound();

        var blocked = await WhyNotAsync(orderId);
        if (blocked is not null)
        {
            TempData["FlashError"] = blocked;
            return RedirectToAction("Details", "Orders", new { id = orderId });
        }

        ViewData["Title"] = "Provision connection";
        ViewData["Subtitle"] = "Create the Account IDs and assign equipment.";
        return View(vm);
    }

    // ---------------------------------------------------------------- save
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProvisionFormVm vm)
    {
        var blocked = await WhyNotAsync(vm.OrderId);
        if (blocked is not null)
        {
            TempData["FlashError"] = blocked;
            return RedirectToAction("Details", "Orders", new { id = vm.OrderId });
        }

        var order = await Db.Orders.Include(o => o.ConnectionType).FirstAsync(o => o.OrderId == vm.OrderId);
        var letter = Convert.ToString(order.ConnectionType.Code) ?? "";
        var count = order.NumberOfConnections;

        // Equipment is used for dial-up (modem) and broadband (router or modem). Landline needs none here.
        int? equipmentId = (letter == "D" || letter == "B") ? vm.EquipmentId : null;
        if (equipmentId is int eqId)
        {
            var eq = await Db.Set<Equipment>().AsNoTracking().Where(e => e.EquipmentId == eqId)
                .Select(e => new { e.EquipmentType, e.QuantityInStock }).FirstOrDefaultAsync();
            var type = Convert.ToString(eq?.EquipmentType) ?? "";
            if (eq is null)
                ModelState.AddModelError(nameof(vm.EquipmentId), "That equipment was not found.");
            else if (letter == "D" && type != "Modem")
                ModelState.AddModelError(nameof(vm.EquipmentId), "Dial-up connections use a modem.");
            else if (eq.QuantityInStock < count)
                ModelState.AddModelError(nameof(vm.EquipmentId),
                    $"Only {eq.QuantityInStock} in stock, but this order needs {count}.");
        }

        var city = vm.CityId is int cid
            ? await Db.Cities.AsNoTracking().Where(c => c.CityId == cid).Select(c => new { c.CityId, c.CityCode }).FirstOrDefaultAsync()
            : null;
        if (city is null) ModelState.AddModelError(nameof(vm.CityId), "Choose the city for the Account IDs.");

        if (!ModelState.IsValid || city is null)
        {
            await BuildFormAsync(vm.OrderId, vm);
            ViewData["Title"] = "Provision connection";
            return View(vm);
        }

        // 1. Account IDs first. They use their own command, which must not run inside the transaction below.
        var ids = new List<string>();
        for (var i = 0; i < count; i++)
            ids.Add(await AccountIds.NextAsync(Db, letter, city.CityCode));

        // 2. Everything else in one transaction: stock, connections, order status, history, audit.
        await using var tx = await Db.Database.BeginTransactionAsync();

        if (equipmentId is int useId)
        {
            // Take stock only if enough is left, in one statement, so two technicians
            // cannot both take the last modem.
            var taken = await Db.Set<Equipment>()
                .Where(e => e.EquipmentId == useId && e.QuantityInStock >= count)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.QuantityInStock, e => e.QuantityInStock - count));
            if (taken == 0)
            {
                ModelState.AddModelError(nameof(vm.EquipmentId), "Stock just ran out. Pick another item.");
                await BuildFormAsync(vm.OrderId, vm);
                ViewData["Title"] = "Provision connection";
                return View(vm);
            }
        }

        var now = DateTime.UtcNow;
        foreach (var id in ids)
        {
            Db.Set<Connection>().Add(new Connection
            {
                AccountId = id,
                OrderId = order.OrderId,
                CustomerId = order.CustomerId,
                PlanId = order.PlanId,
                EquipmentId = equipmentId,
                CityId = city.CityId,
                Status = ConnectionStatus.Inactive,   // goes Active when the installation is confirmed
                ActivatedAt = now                      // placeholder, replaced at activation
            });
        }

        var old = order.Status;
        order.Status = OrderStatus.Provisioning;
        AddHistory(order.OrderId, old, OrderStatus.Provisioning, $"{count} Account ID(s) created");
        Audit.Record("Order.Provisioned", "Order", order.OrderId, string.Join(", ", ids));

        await Db.SaveChangesAsync();
        await tx.CommitAsync();

        TempData["Flash"] = count == 1
            ? $"Provisioned. Account ID {ids[0]}."
            : $"Provisioned. {count} Account IDs created.";
        return RedirectToAction("Details", "Orders", new { id = order.OrderId });
    }

    // ------------------------------------------------------------- helpers
    /// <summary>Null when provisioning is allowed, otherwise the reason it is not.</summary>
    private async Task<string?> WhyNotAsync(string orderId)
    {
        var status = await Db.Orders.Where(o => o.OrderId == orderId).Select(o => (OrderStatus?)o.Status).FirstOrDefaultAsync();
        if (status is null) return "Order not found.";
        if (!TechnicalFlow.CanProvision(status.Value)) return "Only a feasible order can be provisioned.";
        if (await Db.Set<Connection>().AnyAsync(c => c.OrderId == orderId)) return "This order already has connections.";
        return null;
    }

    private async Task<ProvisionFormVm?> BuildFormAsync(string orderId, ProvisionFormVm vm)
    {
        var info = await Db.Orders.AsNoTracking().Where(o => o.OrderId == orderId)
            .Select(o => new
            {
                o.OrderId, Customer = o.Customer.FullName, o.InstallationAddress, o.NumberOfConnections,
                TypeName = o.ConnectionType.Name, Code = o.ConnectionType.Code, o.Customer.CityId
            }).FirstOrDefaultAsync();
        if (info is null) return null;

        vm.OrderId = info.OrderId;
        vm.CustomerName = info.Customer;
        vm.InstallationAddress = info.InstallationAddress;
        vm.Connections = info.NumberOfConnections;
        vm.TypeName = info.TypeName;
        vm.TypeLetter = Convert.ToString(info.Code) ?? "";
        vm.CityId ??= info.CityId;      // default: the customer's own city

        var cities = await Db.Cities.AsNoTracking().OrderBy(c => c.CityName)
            .Select(c => new { c.CityId, c.CityName, c.CityCode }).ToListAsync();
        vm.Cities = cities.Select(c => new SelectListItem($"{c.CityName} ({c.CityCode.Trim()})", c.CityId.ToString())).ToList();

        var equipment = await Db.Set<Equipment>().AsNoTracking()
            .Where(e => e.QuantityInStock > 0).OrderBy(e => e.EquipmentType).ThenBy(e => e.Model)
            .Select(e => new { e.EquipmentId, e.EquipmentType, e.Model, e.QuantityInStock }).ToListAsync();
        vm.Equipment = equipment
            .Where(e => vm.TypeLetter != "D" || Convert.ToString(e.EquipmentType) == "Modem")
            .Select(e => new EquipmentOption(e.EquipmentId,
                $"{Convert.ToString(e.EquipmentType)}: {e.Model}", e.QuantityInStock)).ToList();
        return vm;
    }
}
