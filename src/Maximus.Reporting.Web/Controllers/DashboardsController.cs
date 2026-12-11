using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers;

public sealed class DashboardsController : Controller
{
    private readonly UnifiedReportingConfig _config;
    private readonly IDataSourceRegistry _registry;

    public DashboardsController(UnifiedReportingConfig config, IDataSourceRegistry registry)
    {
        _config = config;
        _registry = registry;
    }

    public IActionResult Index()
    {
        ViewBag.Config = _config;
        ViewBag.DataSources = _registry.GetAll();
        return View();
    }
}
