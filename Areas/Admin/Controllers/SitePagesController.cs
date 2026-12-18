using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Areas.Admin.ViewModels;
using Nexus.Data;
using Nexus.Models;
using Nexus.Services;

namespace Nexus.Areas.Admin.Controllers;

/// <summary>The editable pages (About, Terms, Privacy ...). Visitors read them at /info/{slug}.</summary>
public class SitePagesController : AdminBaseController
{
    public SitePagesController(NexusDbContext db, AuditService audit) : base(db, audit) { }

    public async Task<IActionResult> Index()
    {
        var rows = await Db.SitePages.AsNoTracking().OrderBy(p => p.Title)
            .Select(p => new AdmPageRow
            {
                SitePageId = p.SitePageId, Slug = p.Slug, Title = p.Title,
                IsPublished = p.IsPublished, UpdatedAt = p.UpdatedAt,
                UpdatedBy = Db.Users.Where(u => u.UserId == p.UpdatedByUserId).Select(u => u.Username).FirstOrDefault()
            }).ToListAsync();

        ViewData["Title"] = "Pages";
        ViewData["Subtitle"] = "Text pages that visitors read on the public site.";
        return View(rows);
    }

    // --------------------------------------------------------------- create
    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "New page";
        return View("Form", new AdmPageForm());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdmPageForm vm)
    {
        vm.Slug = (vm.Slug ?? "").Trim().ToLowerInvariant();
        await CheckSlugAsync(vm);
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "New page";
            return View("Form", vm);
        }

        var page = new SitePage
        {
            Slug = vm.Slug, Title = vm.Title.Trim(), Body = Clean(vm.Body),
            IsPublished = vm.IsPublished, UpdatedAt = DateTime.UtcNow, UpdatedByUserId = CurrentUserId
        };
        Db.SitePages.Add(page);
        await Db.SaveChangesAsync();
        Audit.Record("Page.Created", "Page", page.SitePageId.ToString(), $"/info/{page.Slug}");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Created page '{page.Title}'.";
        return RedirectToAction(nameof(Index));
    }

    // ----------------------------------------------------------------- edit
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await Db.SitePages.AsNoTracking().FirstOrDefaultAsync(x => x.SitePageId == id);
        if (p is null) return NotFound();

        ViewData["Title"] = "Edit " + p.Title;
        return View("Form", new AdmPageForm
        {
            SitePageId = p.SitePageId, Slug = p.Slug, Title = p.Title, Body = p.Body, IsPublished = p.IsPublished
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AdmPageForm vm)
    {
        var page = await Db.SitePages.FirstOrDefaultAsync(x => x.SitePageId == vm.SitePageId);
        if (page is null) return NotFound();

        vm.Slug = (vm.Slug ?? "").Trim().ToLowerInvariant();
        await CheckSlugAsync(vm);
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = "Edit " + page.Title;
            return View("Form", vm);
        }

        var oldSlug = page.Slug;
        page.Slug = vm.Slug;
        page.Title = vm.Title.Trim();
        page.Body = Clean(vm.Body);
        page.IsPublished = vm.IsPublished;
        page.UpdatedAt = DateTime.UtcNow;
        page.UpdatedByUserId = CurrentUserId;

        Audit.Record("Page.Edited", "Page", page.SitePageId.ToString(),
            oldSlug == page.Slug ? $"/info/{page.Slug}" : $"/info/{oldSlug} -> /info/{page.Slug}");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Saved '{page.Title}'.";
        return RedirectToAction(nameof(Index));
    }

    // ------------------------------------------------- publish / hide
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPublished(int id, bool publish)
    {
        var page = await Db.SitePages.FirstOrDefaultAsync(x => x.SitePageId == id);
        if (page is null) return NotFound();

        page.IsPublished = publish;
        page.UpdatedAt = DateTime.UtcNow;
        page.UpdatedByUserId = CurrentUserId;
        Audit.Record(publish ? "Page.Published" : "Page.Hidden", "Page", id.ToString(), $"/info/{page.Slug}");
        await Db.SaveChangesAsync();

        TempData["Flash"] = publish ? $"'{page.Title}' is visible to visitors." : $"'{page.Title}' is hidden.";
        return RedirectToAction(nameof(Index));
    }

    // --------------------------------------------------------------- delete
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var page = await Db.SitePages.FirstOrDefaultAsync(x => x.SitePageId == id);
        if (page is null) return NotFound();

        Db.SitePages.Remove(page);
        Audit.Record("Page.Deleted", "Page", id.ToString(), $"/info/{page.Slug} ({page.Title})");
        await Db.SaveChangesAsync();

        TempData["Flash"] = $"Deleted '{page.Title}'.";
        return RedirectToAction(nameof(Index));
    }

    // -------------------------------------------------------------- helpers
    private async Task CheckSlugAsync(AdmPageForm vm)
    {
        if (await Db.SitePages.AnyAsync(p => p.Slug == vm.Slug && p.SitePageId != vm.SitePageId))
            ModelState.AddModelError(nameof(vm.Slug), "Another page already uses this address.");
    }

    private static string Clean(string body) => (body ?? "").Replace("\r\n", "\n").Trim();
}
