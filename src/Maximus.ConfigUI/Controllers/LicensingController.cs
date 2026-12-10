using Maximus.ConfigUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Maximus.Licensing;

namespace Maximus.ConfigUI.Controllers;

public class LicensingViewModel
{
    public string MachineIdentity { get; set; } = "";
    public string MachineName { get; set; } = "";
    public string LicensePath { get; set; } = "";
    public bool Enforce { get; set; }
    public LicenseValidationResult Result { get; set; } = null!;
}

[Authorize(Policy = CcsAuthPolicies.LicenseAdmin)]
public class LicensingController : Controller
{
    private readonly ILicenseService _licService;
    private readonly LicensingOptions _opts;
    private readonly ILogger<LicensingController> _log;

    public LicensingController(ILicenseService licService, LicensingOptions opts, ILogger<LicensingController> log)
    {
        _licService = licService;
        _opts = opts;
        _log = log;
    }

    public IActionResult Index()
    {
        var result = _licService.Refresh();
        var vm = new LicensingViewModel
        {
            MachineIdentity = MachineIdentity.Current,
            MachineName = string.IsNullOrWhiteSpace(_opts.Machine) ? "(unknown)" : _opts.Machine,
            LicensePath = _opts.ResolvedPath,
            Enforce = _opts.Enforce,
            Result = result
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(IFormFile? licenseFile, string? tokenText)
    {
        string? content = null;

        if (licenseFile is not null && licenseFile.Length > 0)
        {
            using var reader = new StreamReader(licenseFile.OpenReadStream());
            content = await reader.ReadToEndAsync();
        }
        else if (!string.IsNullOrWhiteSpace(tokenText))
        {
            content = tokenText.Trim();
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            TempData["err"] = "Please select a .lic file or paste the license token.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            // Cryptographically verify the uploaded license BEFORE overwriting any existing .lic on disk.
            var preCheck = LicenseValidator.Validate(content, MachineIdentity.Current, DateTimeOffset.UtcNow);
            if (!preCheck.IsValid)
            {
                TempData["err"] = $"Rejected invalid license ({preCheck.Status}): {preCheck.Reason}";
                return RedirectToAction(nameof(Index));
            }

            var targetPath = _opts.ResolvedPath;
            var dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            await System.IO.File.WriteAllTextAsync(targetPath, content);
            _log.LogInformation("Wrote validated license to {Path}", targetPath);

            var validation = _licService.Refresh();
            if (validation.IsValid)
            {
                TempData["ok"] = $"License installed and validated successfully! Edition: {validation.License?.Edition ?? "Standard"}";
            }
            else
            {
                TempData["err"] = $"License validation failed: {validation.Status} - {validation.Reason}";
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to save license file");
            TempData["err"] = $"Failed to save license: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }
}
