using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Studio.Providers;

public abstract class ProviderBase : IProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public abstract string Name { get; }
    public abstract ProviderType Type { get; }
    public abstract string DisplayName { get; }
    public abstract string DefaultEndpoint { get; }
    public abstract string? DefaultModel { get; }

    public virtual string? ApiKey => Environment.GetEnvironmentVariable($"STUDIO_{Name.ToUpperInvariant()}_KEY")
        ?? Environment.GetEnvironmentVariable($"{Name.ToUpperInvariant()}_API_KEY");

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);

    public virtual ProviderCapabilities Capabilities => ProviderCapabilities.None;

    public abstract Task<string> ChatAsync(string systemPrompt, string userMessage, string? model = null, CancellationToken ct = default);

    protected double? ResolveTemperature() => ProjectWorkspace.SelectedTemperature;
    protected int? ResolveMaxTokens() => ProjectWorkspace.SelectedContextLimit;

    protected async Task<string> SendOpenAiCompatibleAsync(string endpoint, string model, string systemPrompt, string userMessage, CancellationToken ct)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);

        var body = new
        {
            model,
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

    protected async Task<string> SendAnthropicAsync(string endpoint, string model, string systemPrompt, string userMessage, CancellationToken ct)
    {
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("x-api-key", ApiKey);
        client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");

        var body = new
        {
            model,
            system = systemPrompt,
            messages = new[]
            {
                new { role = "user", content = userMessage }
            },
            max_tokens = ResolveMaxTokens() ?? 4096,
            temperature = ResolveTemperature()
        };

        string json = JsonSerializer.Serialize(body, JsonOptions);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await client.PostAsync(endpoint, content, ct);
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return doc.RootElement
            .GetProperty("content")[0]
            .GetProperty("text")
            .GetString() ?? string.Empty;
    }

    protected async Task<string> SendGeminiAsync(string endpoint, string model, string systemPrompt, string userMessage, CancellationToken ct)
    {
        string url = $"{endpoint}/v1beta/models/{model}:generateContent?key={ApiKey}";

        using var client = new HttpClient();

        var body = new
        {
            system_instruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            contents = new[]
            {
                new
                {
                    parts = new[] { new { text = userMessage } }
                }
            },
            generationConfig = ResolveTemperature().HasValue || ResolveMaxTokens().HasValue
                ? new
                {
                    temperature = ResolveTemperature(),
                    maxOutputTokens = ResolveMaxTokens()
                }
                : null
        };

        string json = JsonSerializer.Serialize(body, JsonOptions);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await client.PostAsync(url, content, ct);
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? string.Empty;
    }
}
