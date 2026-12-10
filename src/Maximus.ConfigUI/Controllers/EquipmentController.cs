using Maximus.ConfigUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// Manages multi-site plant hierarchy and multi-equipment profiles (CCS Roller Compactors,
/// Tablet Presses, Fluid Bed Dryers, Bin Blenders, etc.) for Global Pharma operations.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class EquipmentController : Controller
{
    private readonly CcsDbContext _db;

    public EquipmentController(CcsDbContext db) => _db = db;

    public static readonly string[] Categories =
    {
        "RollerCompactor", "TabletPress", "FluidBedDryer", "BinBlender", "Autoclave", "Coater", "Custom"
    };

    public async Task<IActionResult> Index()
    {
        ViewBag.Sites = await _db.SiteConfiguration.OrderBy(s => s.SiteCode).ToListAsync();
        var profiles = await _db.EquipmentProfile
            .Include(p => p.SiteConfiguration)
            .OrderBy(p => p.EquipmentCode)
            .ToListAsync();
        return View(profiles);
    }

    public async Task<IActionResult> Create()
    {
        ViewBag.Categories = Categories;
        ViewBag.Sites = await _db.SiteConfiguration.Where(s => s.IsActive).OrderBy(s => s.SiteName).ToListAsync();
        ViewBag.Templates = await _db.ReportTemplate.Where(t => t.IsActive).OrderBy(t => t.TemplateKey).Select(t => t.TemplateKey).Distinct().ToListAsync();
        return View("Edit", new EquipmentProfile());
    }

    public async Task<IActionResult> Edit(long id)
    {
        var profile = await _db.EquipmentProfile.FindAsync(id);
        if (profile is null) return NotFound();

        ViewBag.Categories = Categories;
        ViewBag.Sites = await _db.SiteConfiguration.Where(s => s.IsActive).OrderBy(s => s.SiteName).ToListAsync();
        ViewBag.Templates = await _db.ReportTemplate.Where(t => t.IsActive).OrderBy(t => t.TemplateKey).Select(t => t.TemplateKey).Distinct().ToListAsync();
        return View(profile);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Save(EquipmentProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.EquipmentCode))
            ModelState.AddModelError(nameof(profile.EquipmentCode), "Equipment Code is required (e.g. CCS720, TP-2000).");
        if (string.IsNullOrWhiteSpace(profile.Name))
            ModelState.AddModelError(nameof(profile.Name), "Equipment Name is required.");

        if (!ModelState.IsValid)
        {
            ViewBag.Categories = Categories;
            ViewBag.Sites = await _db.SiteConfiguration.Where(s => s.IsActive).OrderBy(s => s.SiteName).ToListAsync();
            ViewBag.Templates = await _db.ReportTemplate.Where(t => t.IsActive).OrderBy(t => t.TemplateKey).Select(t => t.TemplateKey).Distinct().ToListAsync();
            return View("Edit", profile);
        }

        if (profile.Id == 0)
        {
            _db.EquipmentProfile.Add(profile);
            TempData["ok"] = $"Created equipment profile '{profile.EquipmentCode}'.";
        }
        else
        {
            var existing = await _db.EquipmentProfile.FindAsync(profile.Id);
            if (existing is null) return NotFound();

            existing.EquipmentCode = profile.EquipmentCode;
            existing.Name = profile.Name;
            existing.Category = profile.Category;
            existing.Model = profile.Model;
            existing.SerialNumber = profile.SerialNumber;
            existing.AssetId = profile.AssetId;
            existing.SiteConfigurationId = profile.SiteConfigurationId;
            existing.DefaultTemplateKey = profile.DefaultTemplateKey;
            existing.ProcessLogTableName = string.IsNullOrWhiteSpace(profile.ProcessLogTableName) ? "DataLog" : profile.ProcessLogTableName;
            existing.BatchSummaryTableName = string.IsNullOrWhiteSpace(profile.BatchSummaryTableName) ? "Batch_Summary" : profile.BatchSummaryTableName;
            existing.IsActive = profile.IsActive;

            TempData["ok"] = $"Saved equipment profile '{profile.EquipmentCode}'.";
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // ---- Sites Management ----
    public IActionResult CreateSite() => View("EditSite", new SiteConfiguration());

    public async Task<IActionResult> EditSite(long id)
    {
        var site = await _db.SiteConfiguration.FindAsync(id);
        if (site is null) return NotFound();
        return View("EditSite", site);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> SaveSite(SiteConfiguration site)
    {
        if (string.IsNullOrWhiteSpace(site.SiteCode))
            ModelState.AddModelError(nameof(site.SiteCode), "Site Code is required.");
        if (string.IsNullOrWhiteSpace(site.CompanyName))
            ModelState.AddModelError(nameof(site.CompanyName), "Company Name is required.");

        if (!ModelState.IsValid) return View("EditSite", site);

        if (site.Id == 0)
        {
            _db.SiteConfiguration.Add(site);
            TempData["ok"] = $"Created site '{site.SiteCode}'.";
        }
        else
        {
            var existing = await _db.SiteConfiguration.FindAsync(site.Id);
            if (existing is null) return NotFound();

            existing.SiteCode = site.SiteCode;
            existing.CompanyName = site.CompanyName;
            existing.SiteName = site.SiteName;
            existing.FacilityCode = site.FacilityCode;
            existing.TimeZoneId = string.IsNullOrWhiteSpace(site.TimeZoneId) ? "UTC" : site.TimeZoneId;
            existing.DateFormat = string.IsNullOrWhiteSpace(site.DateFormat) ? "dd-MMM-yyyy" : site.DateFormat;
            existing.TimeFormat = string.IsNullOrWhiteSpace(site.TimeFormat) ? "HH:mm:ss" : site.TimeFormat;
            existing.FooterText = site.FooterText;
            existing.IsActive = site.IsActive;

            TempData["ok"] = $"Saved site '{site.SiteCode}'.";
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
