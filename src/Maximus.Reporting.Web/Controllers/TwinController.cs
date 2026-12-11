using Maximus.DigitalTwin;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers;

public sealed class TwinController : Controller
{
    private readonly DigitalTwinService _twin;

    public TwinController(DigitalTwinService twin) => _twin = twin;

    public IActionResult Index()
    {
        ViewBag.Tree = _twin.GetHierarchyTree();
        return View();
    }
}
