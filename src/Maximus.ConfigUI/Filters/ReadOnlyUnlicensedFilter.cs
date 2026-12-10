using Maximus.Licensing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Maximus.ConfigUI.Filters;

/// <summary>
/// Enforces View-Only (read-only) mode across ConfigUI whenever the active license is missing,
/// expired, tampered, or invalid (<see cref="LicenseValidationResult.IsValid"/> == false).
/// Allows GET/HEAD/OPTIONS viewing everywhere, authentication (<c>Account</c>), license installation
/// (<c>Licensing</c>), and non-mutating inspection helpers (<c>DryRunPreview</c>, <c>TestConnection</c>).
/// </summary>
public sealed class ReadOnlyUnlicensedFilter : IAsyncActionFilter
{
    private readonly ILicenseService _licService;
    private readonly ITempDataDictionaryFactory _tempDataFactory;

    public ReadOnlyUnlicensedFilter(ILicenseService licService, ITempDataDictionaryFactory tempDataFactory)
    {
        _licService = licService;
        _tempDataFactory = tempDataFactory;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var current = _licService.Current;
        if (current.IsValid)
        {
            await next();
            return;
        }

        var req = context.HttpContext.Request;
        if (HttpMethods.IsGet(req.Method) || HttpMethods.IsHead(req.Method) || HttpMethods.IsOptions(req.Method))
        {
            await next();
            return;
        }

        var ctrl = context.RouteData.Values["controller"]?.ToString() ?? "";
        var act = context.RouteData.Values["action"]?.ToString() ?? "";

        // Always allow sign-in/setup/sign-out and uploading a valid license to activate the product.
        if (string.Equals(ctrl, "Account", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ctrl, "Licensing", StringComparison.OrdinalIgnoreCase))
        {
            await next();
            return;
        }

        // Allow strictly read-only inspection POST endpoints.
        if ((string.Equals(ctrl, "Mappings", StringComparison.OrdinalIgnoreCase) && string.Equals(act, "DryRunPreview", StringComparison.OrdinalIgnoreCase)) ||
            (string.Equals(ctrl, "Reporting", StringComparison.OrdinalIgnoreCase) && string.Equals(act, "TestConnection", StringComparison.OrdinalIgnoreCase)))
        {
            await next();
            return;
        }

        var msg = $"View-only mode: License is {current.Status}. Only viewing is permitted until a valid license is activated on the Licensing page.";

        bool wantsJson =
            string.Equals(req.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase) ||
            req.Headers.Accept.Any(a => a != null && a.Contains("application/json", StringComparison.OrdinalIgnoreCase)) ||
            (req.ContentType?.Contains("application/json", StringComparison.OrdinalIgnoreCase) ?? false);

        if (wantsJson)
        {
            context.Result = new JsonResult(new
            {
                success = false,
                readOnly = true,
                licenseStatus = current.Status.ToString(),
                message = msg
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        var tempData = _tempDataFactory.GetTempData(context.HttpContext);
        tempData["err"] = msg;

        var referer = req.Headers.Referer.ToString();
        if (!string.IsNullOrWhiteSpace(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var refUri)
            && string.Equals(refUri.Host, req.Host.Host, StringComparison.OrdinalIgnoreCase))
        {
            context.Result = new RedirectResult(refUri.PathAndQuery);
        }
        else
        {
            context.Result = new RedirectToActionResult("Index", ctrl.Length > 0 ? ctrl : "Home", null);
        }
    }
}
