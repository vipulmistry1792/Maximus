using Maximus.AI;
using Maximus.Predictive;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers;

public sealed class InsightsController : Controller
{
    private readonly AiReportingAssistantService _ai;
    private readonly PredictiveModelRegistryService _registry;
    private readonly PredictiveAnalyticsEngine _predictive;

    public InsightsController(
        AiReportingAssistantService ai,
        PredictiveModelRegistryService registry,
        PredictiveAnalyticsEngine predictive)
    {
        _ai = ai;
        _registry = registry;
        _predictive = predictive;
    }

    public IActionResult Index()
    {
        ViewBag.AiAudit = _ai.GetAuditLog();
        ViewBag.Models = _registry.ListAll();
        ViewBag.Alerts = _predictive.GetAlerts();
        return View();
    }
}
