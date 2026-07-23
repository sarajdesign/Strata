using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Studio.Providers;

public class OpenRouterProvider : ProviderBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public override string Name => "openrouter";
    public override ProviderType Type => ProviderType.OpenRouter;
    public override string DisplayName => "OpenRouter";
    public override string DefaultEndpoint => "https://openrouter.ai/api/v1/chat/completions";
    public override string? DefaultModel => "openai/gpt-4o";
    public override ProviderCapabilities Capabilities => new(SupportsStreaming: true, SupportsFunctionCalling: true, SupportsVision: true, MaxContextLength: null);

    public override async Task<string> ChatAsync(string systemPrompt, string userMessage, string? model, CancellationToken ct)
    {
        string resolvedModel = model ?? DefaultModel ?? "openai/gpt-4o";
        string endpoint = ProjectWorkspace.SelectedProviderEndpoint ?? DefaultEndpoint;

        using var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);
        client.DefaultRequestHeaders.Add("HTTP-Referer", "https://github.com/StudioCLI");
        client.DefaultRequestHeaders.Add("X-OpenRouter-Title", "StudioCLI");

        var body = new
        {
            model = resolvedModel,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userMessage }
            },
            temperature = ResolveTemperature(),
            max_tokens = ResolveMaxTokens()
        };

        string json = JsonSerializer.Serialize(body, JsonOptions);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await client.PostAsync(endpoint, content, ct);
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;
    }
}
