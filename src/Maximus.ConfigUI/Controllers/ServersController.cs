using Maximus.ConfigUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// "Which protocol do I use?" — CRUD over ServerConfiguration. Choosing Simulation / OPC DA /
/// OPC UA / Siemens S7 / Modbus TCP / Modbus RTU / EtherNet/IP / MQTT / BACnet here is all it takes:
/// the service reloads and OpcProviderFactory builds the matching provider. No redeploy, no JSON editing.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class ServersController : Controller
{
    private readonly CcsDbContext _db;
    public ServersController(CcsDbContext db) => _db = db;

    // Derived from the OpcProtocol enum so the UI can never drift from the protocols the collector supports.
    public static readonly string[] Protocols = Enum.GetNames<Maximus.Core.Enums.OpcProtocol>();

    public async Task<IActionResult> Index() =>
        View(await _db.ServerConfiguration.OrderBy(x => x.ServerId).ToListAsync());

    [Authorize(Policy = CcsAuthPolicies.Engineering)]
    public IActionResult Create()
    {
        ViewBag.Protocols = Protocols;
        return View("Edit", new ServerConfiguration { ServerId = "CCS-LINE-1", Name = "CCS Line 1" });
    }

    public async Task<IActionResult> Edit(long id)
    {
        var m = await _db.ServerConfiguration.FindAsync(id);
        if (m is null) return NotFound();
        ViewBag.Protocols = Protocols;
        return View(m);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Save(ServerConfiguration model)
    {
        if (!ModelState.IsValid) { ViewBag.Protocols = Protocols; return View("Edit", model); }

        var dup = await _db.ServerConfiguration
            .AnyAsync(x => x.ServerId == model.ServerId && x.Id != model.Id);
        if (dup)
        {
            ModelState.AddModelError(nameof(model.ServerId), "A server with this Id already exists.");
            ViewBag.Protocols = Protocols; return View("Edit", model);
        }

        var user = User.Identity?.Name ?? "configui";
        if (model.Id == 0)
        {
            model.CreatedAtUtc = DateTimeOffset.UtcNow; model.CreatedBy = user;
            _db.ServerConfiguration.Add(model);
        }
        else
        {
            model.ModifiedAtUtc = DateTimeOffset.UtcNow; model.ModifiedBy = user;
            _db.ServerConfiguration.Update(model);
        }
        await _db.SaveChangesAsync();
        TempData["ok"] = $"Server '{model.ServerId}' saved with protocol {model.Protocol}. The service reloads shortly.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Toggle(long id)
    {
        var m = await _db.ServerConfiguration.FindAsync(id);
        if (m is not null) { m.Enabled = !m.Enabled; m.ModifiedAtUtc = DateTimeOffset.UtcNow; await _db.SaveChangesAsync(); }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Delete(long id)
    {
        var m = await _db.ServerConfiguration.FindAsync(id);
        if (m is not null) { _db.Remove(m); await _db.SaveChangesAsync(); TempData["ok"] = "Server deleted."; }
        return RedirectToAction(nameof(Index));
    }
}
