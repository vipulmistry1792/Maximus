using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Maximus.ConfigUI.Models;
using Maximus.ConfigUI.Services;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// Edits <c>Maximus.Reporting.Desktop\appsettings.json</c> — the batch-reporting desktop
/// application's configuration — from this site, so a site engineer changes the company name,
/// the equipment identity, the report layout switches or the alarm/trend/audit SQL without
/// opening a text editor on the reporting PC and without the risk of leaving behind a JSON file
/// the application refuses to start on.
///
/// <para><b>Two databases, two clocks.</b> The page keeps the sections apart deliberately.
/// <c>Ccs:Database</c> is the CCS platform database whose <c>AlarmHistory</c> is already on
/// the operator's local clock (offset 0). <c>Ccs:AuditDatabase</c> is the separate WinCC
/// database holding <c>cl_traildata</c>, stored in UTC and therefore shifted by -330 on an IST
/// site. Mixing the two up is the single most common cause of a report printing an empty audit
/// page, so the offsets sit next to the queries they apply to and the validator warns when they
/// look wrong.</para>
///
/// <para><b>The desktop app must be restarted after a save.</b> Its composition root binds
/// <c>ReportingOptions</c>, <c>BatchDataOptions</c> and <c>AuditDatabaseOptions</c> once into
/// singletons at startup, so although the file is loaded with <c>reloadOnChange: true</c> the
/// running instance keeps the values it started with.</para>
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class ReportingController : Controller
{
    private readonly DesktopSettingsService _settings;
    private readonly ILogger<ReportingController> _log;

    public ReportingController(DesktopSettingsService settings, ILogger<ReportingController> log)
    {
        _settings = settings;
        _log = log;
    }

    /// <summary>Skins the desktop shell offers. Free text is still accepted.</summary>
    public static readonly string[] Skins =
    {
        "The Bezier", "Office 2019 Colorful", "Office 2019 White", "Office 2019 Black",
        "Visual Studio 2013 Light", "WXI", "Basic"
    };

    public static readonly string[] PageSizes = { "A4", "Letter", "Legal", "A3" };
    public static readonly string[] Providers = { "SqlServer", "PostgreSql", "MySql", "Sqlite" };

    public IActionResult Index(string? path)
    {
        try
        {
            var model = _settings.Load(path);
            LoadLists();
            return View(model);
        }
        catch (UnauthorizedAccessException ex)
        {
            TempData["err"] = ex.Message;
            var fallback = _settings.Load(null);
            LoadLists();
            return View(fallback);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public IActionResult Save(DesktopSettingsModel model)
    {
        foreach (var (field, message) in _settings.ValidateForSave(model))
            ModelState.AddModelError(field, message);

        if (!ModelState.IsValid)
        {
            // Keep the operator's edits on screen rather than discarding them behind an error.
            model.Warnings = _settings.Validate(model);
            model.Backups = string.IsNullOrWhiteSpace(model.FilePath)
                ? new List<string>()
                : _settings.ListBackups(model.FilePath);
            LoadLists();
            return View("Index", model);
        }

        try
        {
            var user = User.Identity?.Name ?? "configui";
            var backup = _settings.Save(model, user);

            TempData["ok"] = backup is null
                ? $"Created {model.FilePath}. Restart Maximus.Reporting.Desktop for it to take effect."
                : $"Saved {model.FilePath} (previous version kept as {Path.GetFileName(backup)}). " +
                  "Restart Maximus.Reporting.Desktop for the change to take effect.";
        }
        catch (UnauthorizedAccessException)
        {
            ModelState.AddModelError(nameof(model.FilePath),
                "Access denied writing that file. The account running this site needs Modify rights " +
                "on the reporting application's folder.");
            LoadLists();
            return View("Index", model);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to save desktop settings to {Path}", model.FilePath);
            ModelState.AddModelError(nameof(model.FilePath), $"Could not write the file: {ex.Message}");
            LoadLists();
            return View("Index", model);
        }

        return RedirectToAction(nameof(Index), new { path = model.FilePath });
    }

    /// <summary>
    /// Opens the connection and runs <c>SELECT 1</c>. Worth doing from this page because the two
    /// connection strings point at different servers and the reporting PC often has rights the
    /// engineer's workstation does not — a string that "looks right" is not evidence.
    ///
    /// <para>It binds the whole form and re-renders it rather than redirecting, so testing a
    /// connection never costs the operator the edits they have not saved yet.</para>
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TestConnection(DesktopSettingsModel model, string which)
    {
        var isAudit = which.Equals("audit", StringComparison.OrdinalIgnoreCase);
        var label = isAudit ? "audit database" : "Maximus database";
        var connectionString = isAudit ? model.Audit.ConnectionString : model.Database.ConnectionString;
        var provider = isAudit ? model.Audit.Provider : model.Database.Provider;

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            TempData["err"] = $"No connection string given for the {label}.";
        }
        else
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var optBuilder = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<Maximus.Infrastructure.Sql.Context.CcsDbContext>();
                Maximus.Infrastructure.Sql.Factory.CcsDbContextFactory.Configure(optBuilder, new Maximus.Configuration.DatabaseOptions
                {
                    Provider = string.IsNullOrWhiteSpace(provider) ? "SqlServer" : provider,
                    ConnectionString = connectionString,
                    CommandTimeoutSeconds = 5
                });

                await using var ctx = new Maximus.Infrastructure.Sql.Context.CcsDbContext(optBuilder.Options);
                var conn = Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.GetDbConnection(ctx.Database);
                await conn.OpenAsync();

                await using var cmd = conn.CreateCommand();
                bool isOracle = provider.Equals("Oracle", StringComparison.OrdinalIgnoreCase);
                cmd.CommandText = isOracle ? "SELECT 1 FROM DUAL" : "SELECT 1";
                cmd.CommandTimeout = 5;
                await cmd.ExecuteScalarAsync();

                sw.Stop();
                TempData["ok"] = $"Connected to the {label} [{provider}] ({conn.DataSource} / {conn.Database}) " +
                                 $"in {sw.ElapsedMilliseconds} ms.";
            }
            catch (Exception ex)
            {
                sw.Stop();
                TempData["err"] = $"Could not connect to the {label}: {ex.Message}";
            }
        }

        model.Warnings = _settings.Validate(model);
        model.Backups = string.IsNullOrWhiteSpace(model.FilePath)
            ? new List<string>()
            : _settings.ListBackups(model.FilePath);
        model.FileExists = !string.IsNullOrWhiteSpace(model.FilePath) && System.IO.File.Exists(model.FilePath);

        LoadLists();
        return View("Index", model);
    }

    /// <summary>Puts a previously saved backup back in place (taking a fresh backup first).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RestoreBackup(string filePath, string backup)
    {
        try
        {
            _settings.Restore(filePath, backup, User.Identity?.Name ?? "configui");
            TempData["ok"] = $"Restored {Path.GetFileName(backup)}. " +
                             "Restart Maximus.Reporting.Desktop for it to take effect.";
        }
        catch (Exception ex)
        {
            TempData["err"] = $"Restore failed: {ex.Message}";
        }
        return RedirectToAction(nameof(Index), new { path = filePath });
    }

    private void LoadLists()
    {
        ViewBag.Skins = Skins;
        ViewBag.PageSizes = PageSizes;
        ViewBag.Providers = Providers;
    }
}
