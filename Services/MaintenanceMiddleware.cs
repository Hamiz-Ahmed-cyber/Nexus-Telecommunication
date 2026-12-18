using System.Net;
using Nexus.Models;

namespace Nexus.Services;

/// <summary>
/// When maintenance mode is on, visitors get a 503 "back soon" page. Still allowed through:
/// signed-in admins, the /Admin area, the sign-in pages, and static files (css, js, images).
/// Must be placed AFTER UseAuthentication so the admin's sign-in is already known.
/// </summary>
public class MaintenanceMiddleware
{
    private readonly RequestDelegate _next;

    public MaintenanceMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext ctx, SettingsService settings)
    {
        if (IsExempt(ctx.Request.Path) || ctx.User.IsInRole(RoleNames.Admin))
        {
            await _next(ctx);
            return;
        }

        bool on;
        try { on = await settings.IsMaintenanceOnAsync(); }
        catch { on = false; }            // if the database is down, do not make things worse

        if (!on)
        {
            await _next(ctx);
            return;
        }

        var message = await settings.GetAsync(SettingKeys.MaintenanceMessage, "We will be back shortly.");
        var phone = await settings.GetAsync(SettingKeys.SupportPhone);
        var company = await settings.GetAsync(SettingKeys.CompanyName, "Nexus");

        ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        ctx.Response.Headers["Retry-After"] = "3600";
        ctx.Response.ContentType = "text/html; charset=utf-8";
        await ctx.Response.WriteAsync(Page(WebUtility.HtmlEncode(company), WebUtility.HtmlEncode(message), WebUtility.HtmlEncode(phone)));
    }

    private static bool IsExempt(PathString path)
    {
        var p = path.Value ?? "/";
        if (p.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase)) return true;
        if (p.StartsWith("/Account", StringComparison.OrdinalIgnoreCase)) return true;
        if (p.StartsWith("/css/", StringComparison.OrdinalIgnoreCase)) return true;
        if (p.StartsWith("/js/", StringComparison.OrdinalIgnoreCase)) return true;
        if (p.StartsWith("/lib/", StringComparison.OrdinalIgnoreCase)) return true;
        return Path.HasExtension(p);          // favicon.ico, images, fonts
    }

    private static string Page(string company, string message, string phone) => $$"""
        <!DOCTYPE html>
        <html lang="en"><head><meta charset="utf-8" />
        <meta name="viewport" content="width=device-width, initial-scale=1" />
        <title>{{company}} - back soon</title>
        <style>
          body{margin:0;min-height:100vh;display:grid;place-items:center;background:#f5f7fa;color:#1d2733;font-family:system-ui,Segoe UI,sans-serif}
          main{max-width:32rem;padding:2rem 1.5rem;text-align:center}
          h1{font-size:1.8rem;margin:0 0 .75rem}
          p{line-height:1.6;margin:.4rem 0}
          .small{color:#5b6773;font-size:.9rem;margin-top:1.5rem}
        </style></head>
        <body><main>
          <h1>{{company}} is down for maintenance</h1>
          <p>{{message}}</p>
          <p class="small">Need help now? Call {{phone}}.</p>
        </main></body></html>
        """;
}
