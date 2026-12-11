using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers;

public sealed class ReportsController : Controller
{
    private readonly UnifiedReportingConfig _config;
    private readonly IDataSourceRegistry _registry;

    public ReportsController(UnifiedReportingConfig config, IDataSourceRegistry registry)
    {
        _config = config;
        _registry = registry;
    }

    public IActionResult Index(string? key = null)
    {
        var reports = _config.Reports.Where(r => r.ShowInWeb).OrderBy(r => r.SortOrder).ToList();
        var active = string.IsNullOrWhiteSpace(key)
            ? reports.FirstOrDefault()
            : reports.FirstOrDefault(r => r.ReportKey.Equals(key, StringComparison.OrdinalIgnoreCase)) ?? reports.FirstOrDefault();

        ViewBag.Config = _config;
        ViewBag.DataSources = _registry.GetAll();
        ViewBag.Reports = reports;
        ViewBag.ActiveReport = active;
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => Problem("An error occurred while processing the reporting request.");
}
