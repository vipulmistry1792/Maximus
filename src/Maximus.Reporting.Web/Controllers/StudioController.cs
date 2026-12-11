using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Import;
using Maximus.Reporting.Engine.Reports;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers;

public sealed class StudioController : Controller
{
    private readonly IDataSourceRegistry _registry;
    private readonly TemplateImportService _importer;
    private readonly UniversalReportFactory _factory;

    public StudioController(
        IDataSourceRegistry registry,
        TemplateImportService importer,
        UniversalReportFactory factory)
    {
        _registry = registry;
        _importer = importer;
        _factory = factory;
    }

    public IActionResult Index()
    {
        ViewBag.DataSources = _registry.GetAll();
        return View();
    }

    public IActionResult ImportSample()
    {
        ViewBag.DataSources = _registry.GetAll();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportSample(
        IFormFile? sampleFile,
        string? dataSourceKey,
        string? tableName,
        CancellationToken ct)
    {
        ViewBag.DataSources = _registry.GetAll();
        if (sampleFile == null || sampleFile.Length == 0)
        {
            ViewBag.Error = "Please select an Excel (.xlsx), PDF (.pdf), or Image (.jpg/.png) sample file.";
            return View();
        }

        using var stream = sampleFile.OpenReadStream();
        var result = await _importer.ImportSampleAsync(
            stream,
            sampleFile.FileName,
            sampleFile.ContentType,
            dataSourceKey,
            tableName,
            _factory.TemplateDirectory,
            ct);

        ViewBag.ImportResult = result;
        return View();
    }
}
