using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Studio.Logging;
using Studio.Tools;

namespace Studio.Providers;

public abstract class ProviderBase : IProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly Random Jitter = new();
    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(300)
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
        Logger.Debug(LogCategory.Model, $"ChatAsync ({Name}): {model}", $"{{\"promptLen\":{system.Length + user.Length}}}");
        var sw = Stopwatch.StartNew();
        return ChatAsync(system, user, model, ct)
            .ContinueWith(t =>
            {
                sw.Stop();
                if (t.IsCompletedSuccessfully)
                    Logger.Debug(LogCategory.Model, $"ChatAsync complete ({Name}): {sw.ElapsedMilliseconds}ms");
                else if (t.IsFaulted)
                    Logger.Error(LogCategory.Model, $"ChatAsync failed ({Name}): {t.Exception?.Message}");
                return new ChatResponse(t.Result, null);
            }, ct);
    }

    protected double? ResolveTemperature() => ProjectWorkspace.SelectedTemperature;
    protected int? ResolveMaxTokens() => ProjectWorkspace.SelectedContextLimit;

    private async Task<HttpResponseMessage> PostAsync(string endpoint, HttpContent content, string? bearerToken, Dictionary<string, string>? extraHeaders, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = content };
        request.Headers.UserAgent.TryParseAdd("opencode/0.1.0");
        if (!string.IsNullOrWhiteSpace(bearerToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        if (extraHeaders is not null)
            foreach (var h in extraHeaders)
                request.Headers.TryAddWithoutValidation(h.Key, h.Value);
        return await Client.SendAsync(request, ct);
    }

    protected async Task<string> SendOpenAiCompatibleAsync(string endpoint, string model, string systemPrompt, string userMessage, CancellationToken ct)
    {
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
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await PostAsync(endpoint, content, ApiKey, null, ct);
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;
    }

    private async Task<(bool shouldRetry, int attempt)> ShouldRetry(int attempt, int maxRetries, string reason, int? delayOverride = null)
    {
        attempt++;
        if (attempt >= maxRetries)
            return (false, attempt);

        int delayMs = delayOverride ?? (int)Math.Pow(2, attempt) * 1000 + Jitter.Next(0, 1000);
        Logger.Warning(LogCategory.Model, $"Retry {attempt}/{maxRetries}: {reason} (waiting {delayMs}ms)");
        Console.Error.WriteLine($"  {reason} Retrying in {delayMs / 1000}s... (attempt {attempt}/{maxRetries})");
        await Task.Delay(delayMs);
        return (true, attempt);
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
        const int maxRetries = 3;
        int attempt = 0;

        while (true)
        {
            if (attempt == 0)
                await RateLimiter.ThrottleAsync();

            var msgs = new List<Dictionary<string, object?>>();
            foreach (var msg in messages)
            {
                var m = new Dictionary<string, object?>
                {
                    ["role"] = msg.Role
                };

                if (msg.ToolCalls is not null && msg.ToolCalls.Count > 0)
                {
                    m["tool_calls"] = msg.ToolCalls.Select(tc => new
                    {
                        id = tc.Id,
                        type = "function",
                        function = new
                        {
                            name = tc.Name,
                            arguments = tc.Arguments
                        }
                    }).ToArray();
                }

                if (msg.ToolCallId is not null)
                    m["tool_call_id"] = msg.ToolCallId;

                if (msg.ContentBlocks is { Count: > 0 })
                {
                    m["content"] = msg.ContentBlocks.Select<ContentBlock, object>(cb => cb.Type == "image"
                        ? new { type = "image_url", image_url = new { url = cb.ImageData } }
                        : new { type = "text", text = cb.Text ?? "" }
                    ).ToArray();
                }
                else
                {
                    m["content"] = msg.Content;
                }

                msgs.Add(m);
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
            var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response;
            try
            {
                response = await PostAsync(endpoint, httpContent, apiKey, extraHeaders, ct);
            }
            catch (HttpRequestException) when (attempt < maxRetries)
            {
                (bool retry, attempt) = await ShouldRetry(attempt, maxRetries, "[429] Rate limited");
                if (retry)
                    continue;
                throw;
            }

            if ((int)response.StatusCode == 429)
            {
                int delayMs;
                string? remaining = null;
                int retryAfterSeconds = 0;
                bool hasRetryAfter = response.Headers.TryGetValues("Retry-After", out var retryValues)
                    && int.TryParse(retryValues.FirstOrDefault(), out retryAfterSeconds);

                const int maxRetryWaitSeconds = 60;
                if (hasRetryAfter && retryAfterSeconds > maxRetryWaitSeconds)
                {
                    Console.Error.WriteLine($"  [429] Rate limit requires waiting {retryAfterSeconds}s. Aborting to avoid blocking the session.");
                    string abortBody = await response.Content.ReadAsStringAsync(ct);
                    string abortMsg = abortBody.Length > 200 ? abortBody[..200] + "..." : abortBody;
                    return new ChatResponse($"HTTP 429 (rate limit exhausted, retry in {retryAfterSeconds}s): {abortMsg}", null);
                }

                if (hasRetryAfter)
                {
                    delayMs = retryAfterSeconds * 1000 + Jitter.Next(0, 1000);
                }
                else
                {
                    delayMs = (int)Math.Pow(2, attempt + 1) * 1000 + Jitter.Next(0, 1000);
                }

                if (response.Headers.TryGetValues("X-RateLimit-Remaining", out var rem))
                    remaining = rem.FirstOrDefault();

                string reason = remaining is not null
                    ? $"[429] Rate limited ({remaining} remaining)"
                    : "[429] Rate limited";

                (bool retry429, attempt) = await ShouldRetry(attempt, maxRetries, reason, delayMs);
                if (retry429)
                    continue;

                Console.Error.WriteLine("  [429] Max retries reached. Consider switching to a different model via \"provider config\".");
                string body429 = await response.Content.ReadAsStringAsync(ct);
                string truncated = body429.Length > 200 ? body429[..200] + "..." : body429;
                return new ChatResponse($"HTTP 429: {truncated}", null);
            }

            string responseBody = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                (bool retryHttp, attempt) = await ShouldRetry(attempt, maxRetries, $"HTTP {(int)response.StatusCode}");
                if (retryHttp)
                    continue;
                string truncated = responseBody.Length > 200 ? responseBody[..200] + "..." : responseBody;
                return new ChatResponse($"HTTP {(int)response.StatusCode}: {truncated}", null);
            }

            using var doc = JsonDocument.Parse(responseBody);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out var errorEl))
            {
                string errorMsg = errorEl.TryGetProperty("message", out var m) ? m.GetString()! : "unknown error";
                (bool retryApi, attempt) = await ShouldRetry(attempt, maxRetries, $"API error: {errorMsg}");
                if (retryApi)
                    continue;
                return new ChatResponse($"API error: {errorMsg}", null);
            }

            if (!root.TryGetProperty("choices", out var choicesEl) || choicesEl.GetArrayLength() == 0)
            {
                (bool retryEmpty, attempt) = await ShouldRetry(attempt, maxRetries, "Empty response from API");
                if (retryEmpty)
                    continue;
                return new ChatResponse("API returned empty response", null);
            }

            var choice = choicesEl[0];
            var message = choice.GetProperty("message");

            int? promptTokens = null;
            int? completionTokens = null;
            if (root.TryGetProperty("usage", out var usageEl))
            {
                if (usageEl.TryGetProperty("prompt_tokens", out var pt))
                    promptTokens = pt.GetInt32();
                if (usageEl.TryGetProperty("completion_tokens", out var ct2))
                    completionTokens = ct2.GetInt32();
            }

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

            return new ChatResponse(textContent, toolCalls, promptTokens, completionTokens);
        }
    }

    protected async Task<string> SendAnthropicAsync(string endpoint, string model, string systemPrompt, string userMessage, CancellationToken ct)
    {
        var headers = new Dictionary<string, string>
        {
            ["x-api-key"] = ApiKey ?? "",
            ["anthropic-version"] = "2023-06-01"
        };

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
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await PostAsync(endpoint, content, null, headers, ct);
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return doc.RootElement
            .GetProperty("content")[0]
            .GetProperty("text")
            .GetString() ?? string.Empty;
    }

    protected async Task<ChatResponse> SendAnthropicWithToolsAsync(
        string endpoint,
        string model,
        List<ChatMessage> messages,
        List<ToolDefinition>? tools,
        CancellationToken ct)
    {
        var headers = new Dictionary<string, string>
        {
            ["x-api-key"] = ApiKey ?? "",
            ["anthropic-version"] = "2023-06-01"
        };

        const int maxRetries = 3;
        int attempt = 0;

        while (true)
        {
            if (attempt == 0)
                await RateLimiter.ThrottleAsync();

            string? systemPrompt = null;
            var anthropicMessages = new List<object>();

            foreach (var msg in messages)
            {
                if (msg.Role == "system")
                {
                    systemPrompt = msg.Content;
                    continue;
                }

                if (msg.Role == "tool")
                {
                    object toolContent;
                    if (msg.ContentBlocks is { Count: > 0 })
                    {
                        toolContent = msg.ContentBlocks.Select(cb => cb.Type == "image"
                            ? (object)new
                            {
                                type = "image",
                                source = new
                                {
                                    type = "base64",
                                    media_type = cb.MimeType ?? "image/png",
                                    data = StripDataUrlPrefix(cb.ImageData ?? "")
                                }
                            }
                            : (object)new { type = "text", text = cb.Text ?? "" }
                        ).ToArray();
                    }
                    else
                    {
                        toolContent = msg.Content ?? "";
                    }

                    anthropicMessages.Add(new
                    {
                        role = "user",
                        content = new[]
                        {
                            new
                            {
                                type = "tool_result",
                                tool_use_id = msg.ToolCallId,
                                content = toolContent
                            }
                        }
                    });
                }
                else if (msg.ToolCalls is { Count: > 0 })
                {
                    var blocks = new List<object>();
                    if (msg.ContentBlocks is { Count: > 0 })
                    {
                        foreach (var cb in msg.ContentBlocks)
                        {
                            if (cb.Type == "image")
                                blocks.Add(new
                                {
                                    type = "image",
                                    source = new
                                    {
                                        type = "base64",
                                        media_type = cb.MimeType ?? "image/png",
                                        data = StripDataUrlPrefix(cb.ImageData ?? "")
                                    }
                                });
                            else
                                blocks.Add(new { type = "text", text = cb.Text ?? "" });
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(msg.Content))
                    {
                        blocks.Add(new { type = "text", text = msg.Content });
                    }
                    foreach (var tc in msg.ToolCalls)
                    {
                        blocks.Add(new
                        {
                            type = "tool_use",
                            id = tc.Id,
                            name = tc.Name,
                            input = JsonSerializer.Deserialize<JsonElement>(tc.Arguments)
                        });
                    }
                    anthropicMessages.Add(new { role = msg.Role, content = blocks.ToArray() });
                }
                else
                {
                    object contentBlocks;
                    if (msg.ContentBlocks is { Count: > 0 })
                    {
                        contentBlocks = msg.ContentBlocks.Select(cb => cb.Type == "image"
                            ? (object)new
                            {
                                type = "image",
                                source = new
                                {
                                    type = "base64",
                                    media_type = cb.MimeType ?? "image/png",
                                    data = StripDataUrlPrefix(cb.ImageData ?? "")
                                }
                            }
                            : (object)new { type = "text", text = cb.Text ?? "" }
                        ).ToArray();
                    }
                    else
                    {
                        contentBlocks = new[] { new { type = "text", text = msg.Content ?? "" } };
                    }

                    anthropicMessages.Add(new
                    {
                        role = msg.Role,
                        content = contentBlocks
                    });
                }
            }

            var body = new Dictionary<string, object?>
            {
                ["model"] = model,
                ["messages"] = anthropicMessages,
                ["max_tokens"] = ResolveMaxTokens() ?? 4096,
                ["temperature"] = ResolveTemperature()
            };

            if (systemPrompt is not null)
                body["system"] = systemPrompt;

            if (tools is { Count: > 0 })
            {
                body["tools"] = tools.Select(t => new
                {
                    name = t.Name,
                    description = t.Description,
                    input_schema = new
                    {
                        type = "object",
                        properties = t.Parameters,
                        required = t.Required
                    }
                }).ToArray();
            }

            string json = JsonSerializer.Serialize(body, JsonOptions);
            var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response;
            try
            {
                response = await PostAsync(endpoint, httpContent, null, headers, ct);
            }
            catch (HttpRequestException) when (attempt < maxRetries)
            {
                (bool retry, attempt) = await ShouldRetry(attempt, maxRetries, "[429] Rate limited");
                if (retry) continue;
                throw;
            }

            if ((int)response.StatusCode == 429)
            {
                int delayMs = (int)Math.Pow(2, attempt + 1) * 1000 + Jitter.Next(0, 1000);
                (bool retry429, attempt) = await ShouldRetry(attempt, maxRetries, "[429] Rate limited", delayMs);
                if (retry429) continue;
                string body429 = await response.Content.ReadAsStringAsync(ct);
                return new ChatResponse($"HTTP 429: {(body429.Length > 200 ? body429[..200] + "..." : body429)}", null);
            }

            string responseBody = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                (bool retryHttp, attempt) = await ShouldRetry(attempt, maxRetries, $"HTTP {(int)response.StatusCode}");
                if (retryHttp) continue;
                return new ChatResponse($"HTTP {(int)response.StatusCode}: {(responseBody.Length > 200 ? responseBody[..200] + "..." : responseBody)}", null);
            }

            using var doc = JsonDocument.Parse(responseBody);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out var errorEl))
            {
                string errorMsg = errorEl.TryGetProperty("message", out var m) ? m.GetString()! : "unknown error";
                (bool retryApi, attempt) = await ShouldRetry(attempt, maxRetries, $"API error: {errorMsg}");
                if (retryApi) continue;
                return new ChatResponse($"API error: {errorMsg}", null);
            }

            string? textContent = null;
            List<ToolCall>? toolCalls = null;

            if (root.TryGetProperty("content", out var contentEl) && contentEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var block in contentEl.EnumerateArray())
                {
                    string type = block.GetProperty("type").GetString()!;
                    if (type == "text")
                    {
                        string text = block.GetProperty("text").GetString()!;
                        textContent = textContent is null ? text : textContent + "\n" + text;
                    }
                    else if (type == "tool_use")
                    {
                        toolCalls ??= [];
                        string tcId = block.GetProperty("id").GetString()!;
                        string tcName = block.GetProperty("name").GetString()!;
                        string tcArgs = block.GetProperty("input").GetRawText();
                        toolCalls.Add(new ToolCall(tcId, tcName, tcArgs));
                    }
                }
            }

            int? promptTokens = null;
            int? completionTokens = null;
            if (root.TryGetProperty("usage", out var usageEl))
            {
                if (usageEl.TryGetProperty("input_tokens", out var pt))
                    promptTokens = pt.GetInt32();
                if (usageEl.TryGetProperty("output_tokens", out var ot))
                    completionTokens = ot.GetInt32();
            }

            return new ChatResponse(textContent, toolCalls, promptTokens, completionTokens);
        }
    }

    protected async Task<string> SendGeminiAsync(string endpoint, string model, string systemPrompt, string userMessage, CancellationToken ct)
    {
        string url = $"{endpoint}/v1beta/models/{model}:generateContent?key={ApiKey}";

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
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await PostAsync(url, content, null, null, ct);
        response.EnsureSuccessStatusCode();

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? string.Empty;
    }

    protected async Task<ChatResponse> SendGeminiWithToolsAsync(
        string endpoint,
        string model,
        List<ChatMessage> messages,
        List<ToolDefinition>? tools,
        CancellationToken ct)
    {
        string url = $"{endpoint}/v1beta/models/{model}:generateContent?key={ApiKey}";

        const int maxRetries = 3;
        int attempt = 0;

        while (true)
        {
            if (attempt == 0)
                await RateLimiter.ThrottleAsync();

            string? systemPrompt = null;
            var contents = new List<object>();

            foreach (var msg in messages)
            {
                if (msg.Role == "system")
                {
                    systemPrompt = msg.Content;
                    continue;
                }

                string geminiRole = msg.Role switch
                {
                    "assistant" => "model",
                    _ => "user"
                };

                if (msg.Role == "tool")
                {
                    string funcName = "";
                    var lastAssistant = messages.LastOrDefault(m => m.ToolCalls is { Count: > 0 });
                    if (lastAssistant?.ToolCalls is not null)
                    {
                        var match = lastAssistant.ToolCalls.FirstOrDefault(tc => tc.Id == msg.ToolCallId);
                        if (match is not null)
                            funcName = match.Name;
                    }

                    object functionResponseContent;
                    if (msg.ContentBlocks is { Count: > 0 })
                    {
                        functionResponseContent = msg.ContentBlocks;
                    }
                    else
                    {
                        functionResponseContent = new { response = msg.Content ?? "" };
                    }

                    contents.Add(new
                    {
                        role = "user",
                        parts = new[]
                        {
                            new
                            {
                                functionResponse = new
                                {
                                    name = funcName,
                                    response = functionResponseContent
                                }
                            }
                        }
                    });
                }
                else if (msg.ToolCalls is { Count: > 0 })
                {
                    var geminiParts = new List<object>();
                    if (msg.ContentBlocks is { Count: > 0 })
                    {
                        foreach (var cb in msg.ContentBlocks)
                        {
                            if (cb.Type == "image")
                                geminiParts.Add(new
                                {
                                    inlineData = new
                                    {
                                        mimeType = cb.MimeType ?? "image/png",
                                        data = StripDataUrlPrefix(cb.ImageData ?? "")
                                    }
                                });
                            else
                                geminiParts.Add(new { text = cb.Text ?? "" });
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(msg.Content))
                    {
                        geminiParts.Add(new { text = msg.Content });
                    }
                    foreach (var tc in msg.ToolCalls)
                    {
                        geminiParts.Add(new
                        {
                            functionCall = new
                            {
                                name = tc.Name,
                                args = JsonSerializer.Deserialize<JsonElement>(tc.Arguments)
                            }
                        });
                    }
                    contents.Add(new { role = geminiRole, parts = geminiParts.ToArray() });
                }
                else
                {
                    object contentParts;
                    if (msg.ContentBlocks is { Count: > 0 })
                    {
                        contentParts = msg.ContentBlocks.Select<ContentBlock, object>(cb => cb.Type == "image"
                            ? new
                            {
                                inlineData = new
                                {
                                    mimeType = cb.MimeType ?? "image/png",
                                    data = StripDataUrlPrefix(cb.ImageData ?? "")
                                }
                            }
                            : new { text = cb.Text ?? "" }
                        ).ToArray();
                    }
                    else
                    {
                        contentParts = new[] { new { text = msg.Content ?? "" } };
                    }

                    contents.Add(new
                    {
                        role = geminiRole,
                        parts = contentParts
                    });
                }
            }

            var body = new Dictionary<string, object?>
            {
                ["contents"] = contents,
                ["generationConfig"] = ResolveTemperature().HasValue || ResolveMaxTokens().HasValue
                    ? new
                    {
                        temperature = ResolveTemperature(),
                        maxOutputTokens = ResolveMaxTokens()
                    }
                    : null
            };

            if (systemPrompt is not null)
                body["system_instruction"] = new { parts = new[] { new { text = systemPrompt } } };

            if (tools is { Count: > 0 })
            {
                body["tools"] = new[]
                {
                    new
                    {
                        functionDeclarations = tools.Select(t => new
                        {
                            name = t.Name,
                            description = t.Description,
                            parameters = new
                            {
                                type = "object",
                                properties = t.Parameters,
                                required = t.Required
                            }
                        }).ToArray()
                    }
                };
            }

            string json = JsonSerializer.Serialize(body, JsonOptions);
            var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response;
            try
            {
                response = await PostAsync(url, httpContent, null, null, ct);
            }
            catch (HttpRequestException) when (attempt < maxRetries)
            {
                (bool retry, attempt) = await ShouldRetry(attempt, maxRetries, "[429] Rate limited");
                if (retry) continue;
                throw;
            }

            if ((int)response.StatusCode == 429)
            {
                int delayMs = (int)Math.Pow(2, attempt + 1) * 1000 + Jitter.Next(0, 1000);
                (bool retry429, attempt) = await ShouldRetry(attempt, maxRetries, "[429] Rate limited", delayMs);
                if (retry429) continue;
                string body429 = await response.Content.ReadAsStringAsync(ct);
                return new ChatResponse($"HTTP 429: {(body429.Length > 200 ? body429[..200] + "..." : body429)}", null);
            }

            string responseBody = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                (bool retryHttp, attempt) = await ShouldRetry(attempt, maxRetries, $"HTTP {(int)response.StatusCode}");
                if (retryHttp) continue;
                return new ChatResponse($"HTTP {(int)response.StatusCode}: {(responseBody.Length > 200 ? responseBody[..200] + "..." : responseBody)}", null);
            }

            using var doc = JsonDocument.Parse(responseBody);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out var errorEl))
            {
                string errorMsg = errorEl.TryGetProperty("message", out var m) ? m.GetString()! : "unknown error";
                (bool retryApi, attempt) = await ShouldRetry(attempt, maxRetries, $"API error: {errorMsg}");
                if (retryApi) continue;
                return new ChatResponse($"API error: {errorMsg}", null);
            }

            if (!root.TryGetProperty("candidates", out var candidatesEl) || candidatesEl.GetArrayLength() == 0)
            {
                (bool retryEmpty, attempt) = await ShouldRetry(attempt, maxRetries, "Empty response from API");
                if (retryEmpty) continue;
                return new ChatResponse("API returned empty response", null);
            }

            var candidate = candidatesEl[0];
            var geminiContent = candidate.GetProperty("content");
            var parts = geminiContent.GetProperty("parts").EnumerateArray().ToList();

            string? textContent = null;
            List<ToolCall>? toolCalls = null;

            foreach (var part in parts)
            {
                if (part.TryGetProperty("text", out var textEl))
                {
                    string text = textEl.GetString()!;
                    textContent = textContent is null ? text : textContent + "\n" + text;
                }
                else if (part.TryGetProperty("functionCall", out var fcEl))
                {
                    toolCalls ??= [];
                    string fcName = fcEl.GetProperty("name").GetString()!;
                    string fcArgs = fcEl.GetProperty("args").GetRawText();
                    toolCalls.Add(new ToolCall(Guid.NewGuid().ToString("N")[..12], fcName, fcArgs));
                }
            }

            int? promptTokens = null;
            int? completionTokens = null;
            if (root.TryGetProperty("usageMetadata", out var usageEl))
            {
                if (usageEl.TryGetProperty("promptTokenCount", out var pt))
                    promptTokens = pt.GetInt32();
                if (usageEl.TryGetProperty("candidatesTokenCount", out var ct2))
                    completionTokens = ct2.GetInt32();
            }

            return new ChatResponse(textContent, toolCalls, promptTokens, completionTokens);
        }
    }

    protected static string StripDataUrlPrefix(string data)
    {
        if (data is null) return "";
        int comma = data.IndexOf(',');
        return comma >= 0 ? data[(comma + 1)..] : data;
    }
}
