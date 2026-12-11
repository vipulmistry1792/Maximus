using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers;

public sealed class ApprovalsController : Controller
{
    public IActionResult Index() => View();
}
