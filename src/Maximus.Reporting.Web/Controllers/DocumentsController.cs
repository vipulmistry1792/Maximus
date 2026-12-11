using Maximus.Reporting.Engine.Documents;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers;

public sealed class DocumentsController : Controller
{
    private readonly DocumentManagementService _docs;

    public DocumentsController(DocumentManagementService docs) => _docs = docs;

    public IActionResult Index()
    {
        ViewBag.Documents = _docs.ListAll();
        ViewBag.Audit = _docs.GetAccessAudit();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(
        string documentKey,
        string title,
        string category,
        string? equipmentCode,
        IFormFile? file,
        CancellationToken ct)
    {
        if (file != null && file.Length > 0 && !string.IsNullOrWhiteSpace(documentKey))
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            _docs.CreateDraftRevision(new ControlledDocumentUpload
            {
                DocumentKey = documentKey,
                Title = title,
                Category = category,
                EquipmentCode = equipmentCode,
                FileName = file.FileName,
                ContentType = file.ContentType,
                FileBytes = ms.ToArray(),
                CreatedBy = User.Identity?.Name ?? "web-user"
            });
        }
        return RedirectToAction(nameof(Index));
    }
}
