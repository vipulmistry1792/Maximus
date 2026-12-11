using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.AI;

public interface IAiCompletionClient
{
    Task<string> CompleteAsync(
        AiProviderConfig provider,
        string systemPrompt,
        string redactedUserPrompt,
        CancellationToken ct = default);
}

public sealed class HttpOpenAiCompatibleClient : IAiCompletionClient
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    public async Task<string> CompleteAsync(
        AiProviderConfig provider,
        string systemPrompt,
        string redactedUserPrompt,
        CancellationToken ct = default)
    {
        if (provider.ProviderKind == AiProviderKind.LocalOffline || string.IsNullOrWhiteSpace(provider.EndpointUrl))
            return BuildDeterministicAdvisory(redactedUserPrompt);

        var body = JsonSerializer.Serialize(new
        {
            model = provider.ModelName,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = redactedUserPrompt }
            },
            temperature = 0.2
        });

        using var req = new HttpRequestMessage(HttpMethod.Post, provider.EndpointUrl);
        req.Content = new StringContent(body, Encoding.UTF8, "application/json");
        if (!string.IsNullOrWhiteSpace(provider.ApiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", provider.ApiKey);

        using var resp = await Http.SendAsync(req, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
        {
            return choices[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
        }
        if (doc.RootElement.TryGetProperty("message", out var msg) && msg.TryGetProperty("content", out var mc))
        {
            return mc.GetString() ?? string.Empty;
        }
        return json;
    }

    private static string BuildDeterministicAdvisory(string prompt) =>
        $"[Advisory Summary] Analyzed {prompt.Length} redacted characters locally. Review highlighted tables and alarms before GMP sign-off.";
}
