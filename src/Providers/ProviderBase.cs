using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Studio.Tools;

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

    public virtual Task<ChatResponse> ChatAsync(List<ChatMessage> messages, string? model, List<ToolDefinition>? tools, CancellationToken ct)
    {
        string system = messages.FirstOrDefault(m => m.Role == "system")?.Content ?? "";
        string user = messages.LastOrDefault(m => m.Role == "user")?.Content ?? "";
        return ChatAsync(system, user, model, ct)
            .ContinueWith(t => new ChatResponse(t.Result, null), ct);
    }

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

    protected async Task<ChatResponse> SendOpenAiCompatibleWithToolsAsync(
        string endpoint,
        string model,
        List<ChatMessage> messages,
        List<ToolDefinition>? tools,
        string? apiKey,
        Dictionary<string, string>? extraHeaders,
        CancellationToken ct)
    {
        using var client = new HttpClient();
        if (!string.IsNullOrWhiteSpace(apiKey))
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        if (extraHeaders is not null)
        {
            foreach (var h in extraHeaders)
                client.DefaultRequestHeaders.Add(h.Key, h.Value);
        }

        var msgs = new List<object>();
        foreach (var msg in messages)
        {
            if (msg.ToolCalls is not null && msg.ToolCalls.Count > 0)
            {
                msgs.Add(new
                {
                    role = msg.Role,
                    content = msg.Content,
                    tool_calls = msg.ToolCalls.Select(tc => new
                    {
                        id = tc.Id,
                        type = "function",
                        function = new
                        {
                            name = tc.Name,
                            arguments = tc.Arguments
                        }
                    }).ToArray()
                });
            }
            else if (msg.ToolCallId is not null)
            {
                msgs.Add(new
                {
                    role = msg.Role,
                    tool_call_id = msg.ToolCallId,
                    content = msg.Content
                });
            }
            else
            {
                msgs.Add(new
                {
                    role = msg.Role,
                    content = msg.Content
                });
            }
        }

        var body = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["messages"] = msgs,
            ["temperature"] = ResolveTemperature(),
            ["max_tokens"] = ResolveMaxTokens()
        };

        if (tools is not null && tools.Count > 0)
        {
            body["tools"] = tools.Select(t => new
            {
                type = "function",
                function = new
                {
                    name = t.Name,
                    description = t.Description,
                    parameters = new
                    {
                        type = "object",
                        properties = t.Parameters,
                        required = t.Required
                    }
                }
            }).ToArray();
        }

        string json = JsonSerializer.Serialize(body, JsonOptions);
        using var httpContent = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await client.PostAsync(endpoint, httpContent, ct);
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var choice = doc.RootElement.GetProperty("choices")[0];
        var message = choice.GetProperty("message");

        string? textContent = message.TryGetProperty("content", out var contentEl) && contentEl.ValueKind == JsonValueKind.String
            ? contentEl.GetString()
            : null;

        List<ToolCall>? toolCalls = null;
        if (message.TryGetProperty("tool_calls", out var tcEl) && tcEl.ValueKind == JsonValueKind.Array)
        {
            toolCalls = [];
            foreach (var tc in tcEl.EnumerateArray())
            {
                toolCalls.Add(new ToolCall(
                    tc.GetProperty("id").GetString()!,
                    tc.GetProperty("function").GetProperty("name").GetString()!,
                    tc.GetProperty("function").GetProperty("arguments").GetString()!
                ));
            }
        }

        return new ChatResponse(textContent, toolCalls);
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
