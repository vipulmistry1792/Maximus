using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers;

public sealed class MobileController : Controller
{
    public IActionResult Index() => View();
}
