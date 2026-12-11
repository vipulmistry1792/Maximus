using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Import;

namespace Maximus.AI;

/// <summary>
/// Optional Vision AI adapter for <see cref="IVisionBlueprintExtractor"/> used by
/// <see cref="TemplateImportService"/> on scanned PDFs/JPGs/PNGs.
/// </summary>
public sealed class VisionTemplateBlueprintExtractor : IVisionBlueprintExtractor
{
    private readonly AiProviderConfig _provider;
    private readonly IAiCompletionClient _client;

    public VisionTemplateBlueprintExtractor(AiProviderConfig? provider = null, IAiCompletionClient? client = null)
    {
        _provider = provider ?? new AiProviderConfig();
        _client = client ?? new HttpOpenAiCompatibleClient();
    }

    public async Task<TemplateBlueprint?> ExtractAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken ct = default)
    {
        if (_provider.ProviderKind == AiProviderKind.LocalOffline || string.IsNullOrWhiteSpace(_provider.EndpointUrl))
            return null; // Fall back cleanly to deterministic parser

        var prompt = SensitiveDataRedactor.Redact(
            $"Extract TemplateBlueprint JSON (Title, PageSize, Orientation, HeaderFields, Tables, Signatures) for uploaded file '{fileName}' ({contentType}).");

        var json = await _client.CompleteAsync(
            _provider,
            "Return valid TemplateBlueprint JSON only.",
            prompt,
            ct).ConfigureAwait(false);

        return JsonHelper.Deserialize<TemplateBlueprint>(json);
    }
}
