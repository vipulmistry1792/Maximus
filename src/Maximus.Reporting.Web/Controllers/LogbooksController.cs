using Maximus.Reporting.Engine.Logbooks;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers;

public sealed class LogbooksController : Controller
{
    public IActionResult Index()
    {
        ViewBag.Presets = LogbookPresetCatalog.GetCatalogEntries();
        return View();
    }
}
