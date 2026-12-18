using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Models;
using Nexus.ViewModels;

namespace Nexus.Controllers;

public class HomeController : Controller
{
    private readonly NexusDbContext _db;

    public HomeController(NexusDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(string? category)
    {
        var connectionTypes = await _db.ConnectionTypes.AsNoTracking().ToListAsync();

        var query = _db.Plans
            .Include(p => p.ConnectionType)
            .Where(p => p.IsActive)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(p => p.ConnectionType.Name == category || p.ConnectionType.Code == category);
        }

        var plans = await query
            .OrderBy(p => p.ConnectionTypeId)
            .ThenBy(p => p.BaseRate)
            .ToListAsync();

        var catalogPlans = plans.Select(p => new CatalogPlanVm
        {
            PlanId = p.PlanId,
            ConnectionTypeId = p.ConnectionTypeId,
            ConnectionTypeName = p.ConnectionType.Name,
            ConnectionTypeCode = p.ConnectionType.Code,
            PlanName = p.PlanName,
            BillingMode = p.BillingMode,
            BaseRate = p.BaseRate,
            LocalCallRate = p.LocalCallRate,
            StdCallRate = p.StdCallRate,
            SecurityDeposit = p.ConnectionType.SecurityDeposit,
            Speed = ExtractSpeed(p.PlanName, p.ConnectionType.Code),
            IncludedHardware = ExtractHardware(p.ConnectionType.Code),
            IsPopular = p.PlanName.Contains("100") || p.PlanName.Contains("Night Owl"),
            Highlights = GenerateHighlights(p)
        }).ToList();

        var vm = new StorefrontVm
        {
            ConnectionTypes = connectionTypes,
            Plans = catalogPlans,
            SelectedCategory = category
        };

        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var plan = await _db.Plans
            .Include(p => p.ConnectionType)
            .FirstOrDefaultAsync(p => p.PlanId == id && p.IsActive);

        if (plan == null) return NotFound();

        var vm = new CatalogPlanVm
        {
            PlanId = plan.PlanId,
            ConnectionTypeId = plan.ConnectionTypeId,
            ConnectionTypeName = plan.ConnectionType.Name,
            ConnectionTypeCode = plan.ConnectionType.Code,
            PlanName = plan.PlanName,
            BillingMode = plan.BillingMode,
            BaseRate = plan.BaseRate,
            LocalCallRate = plan.LocalCallRate,
            StdCallRate = plan.StdCallRate,
            SecurityDeposit = plan.ConnectionType.SecurityDeposit,
            Speed = ExtractSpeed(plan.PlanName, plan.ConnectionType.Code),
            IncludedHardware = ExtractHardware(plan.ConnectionType.Code),
            IsPopular = plan.PlanName.Contains("100"),
            Highlights = GenerateHighlights(plan)
        };

        ViewBag.RelatedPlans = await _db.Plans
            .Include(p => p.ConnectionType)
            .Where(p => p.ConnectionTypeId == plan.ConnectionTypeId && p.PlanId != id && p.IsActive)
            .Take(3)
            .ToListAsync();

        ViewBag.Cities = await _db.Cities.OrderBy(c => c.CityName).ToListAsync();

        return View(vm);
    }

    private static string ExtractSpeed(string planName, string code)
    {
        if (planName.Contains("300")) return "300 Mbps Optical";
        if (planName.Contains("100")) return "100 Mbps Symmetrical";
        if (planName.Contains("50")) return "50 Mbps High-Speed";
        if (code == "D") return "56 Kbps Dedicated Copper";
        if (code == "T") return "HD Crystal Voice QoS";
        return "Broadband Optical Line";
    }

    private static string ExtractHardware(string code)
    {
        return code switch
        {
            "B" => "Wi-Fi 6 Optical Terminal & Dual-Band Router",
            "D" => "V.92 High-Speed Fax/Dial Modem",
            "T" => "Digital Landline Terminal & Caller ID Unit",
            _ => "Standard Nexus Terminal"
        };
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    private static List<string> GenerateHighlights(Plan p)
    {
        var list = new List<string>();
        if (p.ConnectionType.Code == "B")
        {
            list.Add("Unlimited high-speed optical fibre data");
            list.Add("Includes dual-band Wi-Fi optical router");
            list.Add("24/7 dedicated priority technical support");
            list.Add("99.9% uptime SLA guarantee");
        }
        else if (p.ConnectionType.Code == "D")
        {
            list.Add("Reliable dedicated dial-up copper connection");
            list.Add(p.BillingMode == "Hourly" ? "Pay only for active connected hours" : "Unlimited dial-up monthly access");
            list.Add("Modem hardware support included");
        }
        else // "T" Landline
        {
            list.Add("High-definition crystal clear voice network");
            list.Add($"Local call rate: ${(p.LocalCallRate ?? 0.05m):N2}/min");
            list.Add($"STD long-distance rate: ${(p.StdCallRate ?? 0.15m):N2}/min");
            list.Add("Caller ID and Call Waiting included");
        }
        return list;
    }
}
