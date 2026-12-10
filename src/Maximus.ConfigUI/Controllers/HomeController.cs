using Maximus.ConfigUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Controllers;

/// <summary>Dashboard: one-glance summary of what is configured and what the service is doing.</summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class HomeController : Controller
{
    private readonly CcsDbContext _db;
    public HomeController(CcsDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        ViewBag.Servers      = await _db.ServerConfiguration.CountAsync();
        ViewBag.ServersOn    = await _db.ServerConfiguration.CountAsync(x => x.Enabled);
        ViewBag.Tags         = await _db.TagMaster.CountAsync();
        ViewBag.Alarms       = await _db.AlarmConfiguration.CountAsync(x => x.Enabled);
        ViewBag.Mappings     = await _db.TagWriteMapping.CountAsync(x => x.Enabled);
        ViewBag.Protocols    = await _db.ServerConfiguration.Where(x => x.Enabled)
                                        .Select(x => x.Protocol).Distinct().ToListAsync();
        ViewBag.History      = await _db.TagHistory.CountAsync();
        ViewBag.ActiveAlarms = await _db.AlarmHistory.CountAsync(x => x.ClearedUtc == null);

        // Open write-failure alarms (State 900) — a batch record that was NOT saved. Surfaced on
        // the dashboard because it is the one condition here that means data is already missing,
        // rather than merely that something is configured or not.
        try
        {
            ViewBag.WriteFailures = await _db.AlarmHistory
                .CountAsync(x => x.ClearedUtc == null && x.State == 900);
        }
        catch
        {
            ViewBag.WriteFailures = 0;   // WriteFailureAction not provisioned yet
        }
        ViewBag.Logging      = await _db.LoggingConfiguration.FirstOrDefaultAsync(x => x.IsActive);
        return View();
    }

    public IActionResult Error() => View();
}
