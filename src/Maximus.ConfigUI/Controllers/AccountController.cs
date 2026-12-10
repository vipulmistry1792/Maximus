using Maximus.ConfigUI.Services;
using Maximus.Core.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Maximus.ConfigUI.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    private readonly ConfigUiAuthService _auth;
    private readonly SessionRevocationRegistry _revocations;
    private readonly ISecurityAuditService _audit;

    public AccountController(ConfigUiAuthService auth, SessionRevocationRegistry revocations, ISecurityAuditService audit)
    {
        _auth = auth;
        _revocations = revocations;
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> Login(string? returnUrl = null, CancellationToken ct = default)
    {
        if (await _auth.RequiresFirstTimeSetupAsync(ct))
            return RedirectToAction(nameof(Setup));

        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string username, string password, string? returnUrl = null, CancellationToken ct = default)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var res = await _auth.AuthenticateAsync(username, password, ip, ct);
        if (!res.Succeeded || res.Principal is null)
        {
            if (res.RequiresSetup) return RedirectToAction(nameof(Setup));
            ViewBag.Error = res.ErrorMessage;
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, res.Principal,
            new AuthenticationProperties { IsPersistent = false, AllowRefresh = true });

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public async Task<IActionResult> Setup(CancellationToken ct = default)
    {
        if (!await _auth.RequiresFirstTimeSetupAsync(ct))
            return RedirectToAction(nameof(Login));
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("login")]
    public async Task<IActionResult> Setup(string username, string password, string confirmPassword, CancellationToken ct = default)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var res = await _auth.InitializeFirstAdminAsync(username, password, confirmPassword, ip, ct);
        if (!res.IsValid)
        {
            ViewBag.Error = string.Join(" ", res.Errors);
            return View();
        }
        TempData["ok"] = "Initial SuperAdmin account created securely. Please sign in.";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(CancellationToken ct = default)
    {
        var sid = User.FindFirst("ccs:sid")?.Value;
        if (!string.IsNullOrWhiteSpace(sid))
            _revocations.RevokeSession(sid);

        await _audit.RecordAsync(new SecurityAuditEvent(
            DateTimeOffset.UtcNow, User.Identity?.Name ?? "unknown", "ConfigUI.Logout", "ConfigUI",
            "Allowed", Guid.NewGuid().ToString("N")[..12], "User signed out",
            HttpContext.Connection.RemoteIpAddress?.ToString()), ct);

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();
}
