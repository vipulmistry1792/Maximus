using Maximus.ConfigUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// Web-based Dynamic Report Template Studio.
/// Allows engineers and validation specialists to configure report templates, dynamic sections,
/// table columns, trend charts, and 21 CFR Part 11 sign-off workflows without recompiling C# code.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class TemplatesController : Controller
{
    private readonly CcsDbContext _db;

    public TemplatesController(CcsDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var templates = await _db.ReportTemplate
            .Include(t => t.EquipmentProfile)
            .Include(t => t.SiteConfiguration)
            .Include(t => t.Sections)
            .Include(t => t.Charts)
            .Include(t => t.SignatureWorkflows)
            .OrderBy(t => t.TemplateKey)
            .ThenByDescending(t => t.Revision)
            .ToListAsync();
        return View(templates);
    }

    public async Task<IActionResult> Create()
    {
        ViewBag.EquipmentProfiles = await _db.EquipmentProfile.Where(e => e.IsActive).OrderBy(e => e.Name).ToListAsync();
        ViewBag.Sites = await _db.SiteConfiguration.Where(s => s.IsActive).OrderBy(s => s.SiteName).ToListAsync();
        return View("Edit", new ReportTemplate { TemplateKey = "NEW-TEMPLATE", Status = "Draft" });
    }

    public async Task<IActionResult> Edit(long id)
    {
        var template = await _db.ReportTemplate
            .Include(t => t.Sections)
                .ThenInclude(s => s.Fields)
            .Include(t => t.Charts)
                .ThenInclude(c => c.Series)
            .Include(t => t.SignatureWorkflows)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (template is null) return NotFound();

        ViewBag.EquipmentProfiles = await _db.EquipmentProfile.Where(e => e.IsActive).OrderBy(e => e.Name).ToListAsync();
        ViewBag.Sites = await _db.SiteConfiguration.Where(s => s.IsActive).OrderBy(s => s.SiteName).ToListAsync();
        return View(template);
    }

    public async Task<IActionResult> Preview(long id, long? equipmentId = null)
    {
        var template = await _db.ReportTemplate
            .Include(t => t.EquipmentProfile)
            .Include(t => t.SiteConfiguration)
            .Include(t => t.Sections)
                .ThenInclude(s => s.Fields)
            .Include(t => t.Sections)
                .ThenInclude(s => s.Charts)
                    .ThenInclude(c => c.Series)
            .Include(t => t.Charts)
                .ThenInclude(c => c.Series)
            .Include(t => t.SignatureWorkflows)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (template is null) return NotFound();

        ViewBag.AllTemplates = await _db.ReportTemplate.Where(t => t.IsActive).OrderBy(t => t.Name).ToListAsync();
        ViewBag.EquipmentProfiles = await _db.EquipmentProfile.Where(e => e.IsActive).OrderBy(e => e.Name).ToListAsync();

        if (equipmentId.HasValue)
        {
            ViewBag.SelectedEquipment = await _db.EquipmentProfile.FindAsync(equipmentId.Value);
        }
        else if (template.EquipmentProfile != null)
        {
            ViewBag.SelectedEquipment = template.EquipmentProfile;
        }
        else
        {
            ViewBag.SelectedEquipment = await _db.EquipmentProfile.FirstOrDefaultAsync();
        }

        return View(template);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Save(ReportTemplate model)
    {
        if (string.IsNullOrWhiteSpace(model.TemplateKey))
            ModelState.AddModelError(nameof(model.TemplateKey), "Template Key is required.");
        if (string.IsNullOrWhiteSpace(model.Name))
            ModelState.AddModelError(nameof(model.Name), "Template Name is required.");

        if (!ModelState.IsValid)
        {
            ViewBag.EquipmentProfiles = await _db.EquipmentProfile.Where(e => e.IsActive).OrderBy(e => e.Name).ToListAsync();
            ViewBag.Sites = await _db.SiteConfiguration.Where(s => s.IsActive).OrderBy(s => s.SiteName).ToListAsync();
            return View("Edit", model);
        }

        if (model.Id == 0)
        {
            model.Revision = 1;
            model.ModifiedAtUtc = DateTimeOffset.UtcNow;
            model.ModifiedBy = User.Identity?.Name ?? "Admin";

            // Add default sections if none
            model.Sections = new List<ReportTemplateSection>
            {
                new() { SectionKey = "Cover", Title = "BATCH REPORT", SectionType = "CoverPage", SortOrder = 1 },
                new() { SectionKey = "Params", Title = "PROCESS PARAMETERS", SectionType = "RecipeParameters", SortOrder = 2, PageBreakBefore = true },
                new() { SectionKey = "Alarms", Title = "BATCH ALARMS", SectionType = "Alarms", SortOrder = 3, PageBreakBefore = true },
                new() { SectionKey = "DataLog", Title = "PROCESS DATALOG", SectionType = "ProcessDataLog", SortOrder = 4, PageBreakBefore = true },
                new() { SectionKey = "Audit", Title = "AUDIT LOGS", SectionType = "AuditTrail", SortOrder = 5, PageBreakBefore = true },
                new() { SectionKey = "Charts", Title = "TREND CHARTS", SectionType = "TrendCharts", SortOrder = 6, PageBreakBefore = true },
                new() { SectionKey = "Signatures", Title = "BATCH SIGN-OFF", SectionType = "Signatures", SortOrder = 7 }
            };

            _db.ReportTemplate.Add(model);
            TempData["ok"] = $"Created template '{model.TemplateKey}' (Rev 1).";
        }
        else
        {
            var existing = await _db.ReportTemplate.FindAsync(model.Id);
            if (existing is null) return NotFound();

            existing.Name = model.Name;
            existing.Description = model.Description;
            existing.RecipeType = model.RecipeType;
            existing.EquipmentProfileId = model.EquipmentProfileId;
            existing.SiteConfigurationId = model.SiteConfigurationId;
            existing.Status = model.Status;
            existing.Revision += 1; // Increment revision on change for GAMP 5 compliance
            existing.PageSize = model.PageSize;
            existing.Orientation = model.Orientation;
            existing.RequireSignOff = model.RequireSignOff;
            existing.ShowEmptySections = model.ShowEmptySections;
            existing.IsActive = model.IsActive;
            existing.ModifiedAtUtc = DateTimeOffset.UtcNow;
            existing.ModifiedBy = User.Identity?.Name ?? "Admin";

            TempData["ok"] = $"Saved template '{model.TemplateKey}' (New Rev {existing.Revision}).";
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Clone(long id, string newKey)
    {
        var src = await _db.ReportTemplate
            .Include(t => t.Sections)
                .ThenInclude(s => s.Fields)
            .Include(t => t.Charts)
                .ThenInclude(c => c.Series)
            .Include(t => t.SignatureWorkflows)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (src is null) return NotFound();

        var clone = new ReportTemplate
        {
            TemplateKey = string.IsNullOrWhiteSpace(newKey) ? $"{src.TemplateKey}-COPY" : newKey,
            Name = $"{src.Name} (Copy)",
            Description = src.Description,
            RecipeType = src.RecipeType,
            EquipmentProfileId = src.EquipmentProfileId,
            SiteConfigurationId = src.SiteConfigurationId,
            Status = "Draft",
            Revision = 1,
            IsActive = true,
            PageSize = src.PageSize,
            Orientation = src.Orientation,
            RequireSignOff = src.RequireSignOff,
            ShowEmptySections = src.ShowEmptySections,
            ModifiedAtUtc = DateTimeOffset.UtcNow,
            ModifiedBy = User.Identity?.Name ?? "Admin"
        };

        foreach (var sec in src.Sections)
        {
            var secClone = new ReportTemplateSection
            {
                SectionKey = sec.SectionKey,
                Title = sec.Title,
                SectionType = sec.SectionType,
                SortOrder = sec.SortOrder,
                PageBreakBefore = sec.PageBreakBefore,
                ShowIfEmpty = sec.ShowIfEmpty,
                Description = sec.Description,
                Visible = sec.Visible
            };
            foreach (var fld in sec.Fields)
            {
                secClone.Fields.Add(new ReportTemplateField
                {
                    TableSource = fld.TableSource,
                    SourceField = fld.SourceField,
                    Label = fld.Label,
                    Section = fld.Section,
                    SortOrder = fld.SortOrder,
                    DataType = fld.DataType,
                    FormatString = fld.FormatString,
                    Units = fld.Units,
                    Visible = fld.Visible,
                    Column = fld.Column,
                    WidthPercentage = fld.WidthPercentage,
                    Alignment = fld.Alignment,
                    AggregationType = fld.AggregationType
                });
            }
            clone.Sections.Add(secClone);
        }

        foreach (var chart in src.Charts)
        {
            var chartClone = new ReportTemplateChart
            {
                Title = chart.Title,
                Height = chart.Height,
                SortOrder = chart.SortOrder,
                PrimaryAxisTitle = chart.PrimaryAxisTitle,
                SecondaryAxisTitle = chart.SecondaryAxisTitle,
                PrimaryAxisMin = chart.PrimaryAxisMin,
                PrimaryAxisMax = chart.PrimaryAxisMax,
                PageBreakBefore = chart.PageBreakBefore,
                Visible = chart.Visible
            };
            foreach (var s in chart.Series)
            {
                chartClone.Series.Add(new ReportTemplateChartSeries
                {
                    SourceTag = s.SourceTag,
                    Title = s.Title,
                    SeriesType = s.SeriesType,
                    ColorHex = s.ColorHex,
                    LineWidth = s.LineWidth,
                    UseSecondaryAxis = s.UseSecondaryAxis,
                    SortOrder = s.SortOrder
                });
            }
            clone.Charts.Add(chartClone);
        }

        foreach (var sig in src.SignatureWorkflows)
        {
            clone.SignatureWorkflows.Add(new ReportSignatureWorkflow
            {
                StepNumber = sig.StepNumber,
                RoleName = sig.RoleName,
                Caption = sig.Caption,
                DefaultMeaning = sig.DefaultMeaning,
                IsMandatory = sig.IsMandatory,
                TargetUserColumn = sig.TargetUserColumn,
                TargetDateColumn = sig.TargetDateColumn,
                IsActive = sig.IsActive
            });
        }

        _db.ReportTemplate.Add(clone);
        await _db.SaveChangesAsync();

        TempData["ok"] = $"Cloned template '{src.TemplateKey}' to '{clone.TemplateKey}'.";
        return RedirectToAction(nameof(Index));
    }
}
