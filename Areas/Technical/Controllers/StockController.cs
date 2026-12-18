using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Technical.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Technical.Controllers;

/// <summary>Read-only view of modem and router stock. Admin adds and edits equipment.</summary>
public class StockController : TechnicalBaseController
{
    public StockController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index()
    {
        var rows = await Db.Set<Equipment>().AsNoTracking()
            .OrderBy(e => e.EquipmentType).ThenBy(e => e.Model)
            .Select(e => new
            {
                e.EquipmentId, e.EquipmentType, e.Model, Vendor = e.Vendor.Name,
                e.QuantityInStock, e.UnitPrice, e.MonthlyCharge
            }).ToListAsync();

        var model = rows.Select(e => new StockRow
        {
            EquipmentId = e.EquipmentId, Type = Convert.ToString(e.EquipmentType) ?? "", Model = e.Model,
            Vendor = e.Vendor, Stock = e.QuantityInStock, UnitPrice = e.UnitPrice, MonthlyCharge = e.MonthlyCharge
        }).ToList();

        ViewData["Title"] = "Equipment stock";
        ViewData["Subtitle"] = "What is available to install. Items under " + TechUi.LowStockLevel + " are flagged.";
        return View(model);
    }
}
