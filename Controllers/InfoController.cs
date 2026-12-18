using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Data;
using Nexus.Services;

namespace Nexus.Controllers;

/// <summary>Public pages written in Admin > Settings > Pages. Address: /info/about, /info/terms ...</summary>
public class InfoController : Controller
{
    private readonly NexusDbContext _db;

    public InfoController(NexusDbContext db) => _db = db;

    [HttpGet("info/{slug}")]
    public async Task<IActionResult> Show(string slug)
    {
        var page = await _db.SitePages.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == slug && p.IsPublished);
        if (page is null) return NotFound();

        ViewData["Title"] = page.Title;
        ViewBag.Heading = page.Title;
        ViewBag.Html = SimpleFormatter.ToHtml(page.Body);
        ViewBag.Updated = page.UpdatedAt;
        return View();
    }
}
