using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Nexus.Data;
using Nexus.Models;

namespace Nexus.Services;

public static class SettingKeys
{
    public const string CompanyName = "CompanyName";
    public const string SupportEmail = "SupportEmail";
    public const string SupportPhone = "SupportPhone";
    public const string Address = "Address";
    public const string MaintenanceMode = "MaintenanceMode";
    public const string MaintenanceMessage = "MaintenanceMessage";
}

/// <summary>
/// Reads the SiteSettings table. The whole table is small, so it is cached for 30 seconds:
/// the maintenance check runs on every request and must not hit the database each time.
/// After saving, call Invalidate() so the change shows at once.
/// </summary>
public class SettingsService
{
    private const string CacheKey = "nexus.site-settings";
    private readonly NexusDbContext _db;
    private readonly IMemoryCache _cache;

    public SettingsService(NexusDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<IReadOnlyDictionary<string, string>> GetAllAsync()
    {
        if (_cache.TryGetValue(CacheKey, out Dictionary<string, string>? hit) && hit is not null) return hit;

        var all = await _db.SiteSettings.AsNoTracking().ToDictionaryAsync(s => s.SettingKey, s => s.SettingValue);
        _cache.Set(CacheKey, all, TimeSpan.FromSeconds(30));
        return all;
    }

    public async Task<string> GetAsync(string key, string fallback = "")
    {
        var all = await GetAllAsync();
        return all.TryGetValue(key, out var v) ? v : fallback;
    }

    public async Task<bool> IsMaintenanceOnAsync() =>
        string.Equals(await GetAsync(SettingKeys.MaintenanceMode, "false"), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>Stages a change. The caller saves (together with the audit row) and then calls Invalidate().</summary>
    public async Task SetAsync(string key, string value)
    {
        var row = await _db.SiteSettings.FirstOrDefaultAsync(s => s.SettingKey == key);
        if (row is null)
            _db.SiteSettings.Add(new SiteSetting { SettingKey = key, SettingValue = value, UpdatedAt = DateTime.UtcNow });
        else
        {
            row.SettingValue = value;
            row.UpdatedAt = DateTime.UtcNow;
        }
    }

    public void Invalidate() => _cache.Remove(CacheKey);
}
