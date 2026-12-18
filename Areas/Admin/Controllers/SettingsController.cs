using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>Company details and maintenance mode. The values live in the SiteSettings table.</summary>
public class SettingsController : AdminBaseController
{
    private readonly SettingsService _settings;

    public SettingsController(NexusDbContext db, AuditService audit, SettingsService settings) : base(db, audit)
    {
        _settings = settings;
    }

    public async Task<IActionResult> Index()
    {
        return View(await LoadAsync(null, null));
    }

    // --------------------------------------------------------- general
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGeneral([Bind(Prefix = "General")] AdmGeneralSettingsForm general)
    {
        // The maintenance fields are not part of this form, so their (empty) errors must not block saving.
        foreach (var key in ModelState.Keys.Where(k => !k.StartsWith("General.")).ToList()) ModelState.Remove(key);

        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "Settings";
            return View("Index", await LoadAsync(general, null));
        }

        await _settings.SetAsync(SettingKeys.CompanyName, general.CompanyName.Trim());
        await _settings.SetAsync(SettingKeys.SupportEmail, general.SupportEmail.Trim());
        await _settings.SetAsync(SettingKeys.SupportPhone, general.SupportPhone.Trim());
        await _settings.SetAsync(SettingKeys.Address, general.Address.Trim());
        Audit.Record("Settings.Saved", "Settings", null, "Company details updated");
        await Db.SaveChangesAsync();
        _settings.Invalidate();

        TempData["Flash"] = "Company details saved.";
        return RedirectToAction(nameof(Index));
    }

    // ----------------------------------------------------- maintenance
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetMaintenance([Bind(Prefix = "Maintenance")] AdmMaintenanceForm maintenance)
    {
        foreach (var key in ModelState.Keys.Where(k => !k.StartsWith("Maintenance.")).ToList()) ModelState.Remove(key);

        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "Settings";
            return View("Index", await LoadAsync(null, maintenance));
        }

        await _settings.SetAsync(SettingKeys.MaintenanceMode, maintenance.Enabled ? "true" : "false");
        await _settings.SetAsync(SettingKeys.MaintenanceMessage, maintenance.Message.Trim());
        Audit.Record(maintenance.Enabled ? "Maintenance.Enabled" : "Maintenance.Disabled", "Settings", null,
            maintenance.Enabled ? maintenance.Message.Trim() : null);
        await Db.SaveChangesAsync();
        _settings.Invalidate();

        TempData["Flash"] = maintenance.Enabled
            ? "Maintenance mode is ON. Visitors see the maintenance page; admins can still sign in."
            : "Maintenance mode is OFF. The site is open to everyone.";
        return RedirectToAction(nameof(Index));
    }

    // -------------------------------------------------------------- helpers
    /// <summary>Builds the page from the database; a form the user just submitted (with errors) replaces its stored copy.</summary>
    private async Task<AdmSettingsPageVm> LoadAsync(AdmGeneralSettingsForm? general, AdmMaintenanceForm? maintenance)
    {
        var all = await _settings.GetAllAsync();
        string Get(string key) => all.TryGetValue(key, out var v) ? v : "";

        ViewData["Title"] = "Settings";
        ViewData["Subtitle"] = "Company details and maintenance mode.";
        return new AdmSettingsPageVm
        {
            General = general ?? new AdmGeneralSettingsForm
            {
                CompanyName = Get(SettingKeys.CompanyName), SupportEmail = Get(SettingKeys.SupportEmail),
                SupportPhone = Get(SettingKeys.SupportPhone), Address = Get(SettingKeys.Address)
            },
            Maintenance = maintenance ?? new AdmMaintenanceForm
            {
                Enabled = string.Equals(Get(SettingKeys.MaintenanceMode), "true", StringComparison.OrdinalIgnoreCase),
                Message = Get(SettingKeys.MaintenanceMessage)
            },
            OpenErrors = await Db.ErrorLogs.CountAsync(e => !e.IsResolved)
        };
    }
}
