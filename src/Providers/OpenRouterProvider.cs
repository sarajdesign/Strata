using Studio.Tools;

namespace Studio.Providers;

public class OpenRouterProvider : ProviderBase
{
    public override string Name => "openrouter";
    public override ProviderType Type => ProviderType.OpenRouter;
    public override string DisplayName => "OpenRouter";
    public override string DefaultEndpoint => "https://openrouter.ai/api/v1/chat/completions";
    public override string? DefaultModel => "openai/gpt-4o";
    public override ProviderCapabilities Capabilities => new(SupportsStreaming: true, SupportsFunctionCalling: true, SupportsVision: true, MaxContextLength: null);

    public override Task<string> ChatAsync(string systemPrompt, string userMessage, string? model, CancellationToken ct)
    {
        string resolvedModel = model ?? DefaultModel ?? "openai/gpt-4o";
        string endpoint = ProjectWorkspace.SelectedProviderEndpoint ?? DefaultEndpoint;
        return SendOpenAiCompatibleAsync(endpoint, resolvedModel, systemPrompt, userMessage, ct);
    }

    public override Task<ChatResponse> ChatAsync(List<ChatMessage> messages, string? model, List<ToolDefinition>? tools, CancellationToken ct)
    {
        string resolvedModel = model ?? DefaultModel ?? "openai/gpt-4o";
        string endpoint = ProjectWorkspace.SelectedProviderEndpoint ?? DefaultEndpoint;
        var headers = new Dictionary<string, string>
        {
            ["HTTP-Referer"] = "https://github.com/StudioCLI",
            ["X-OpenRouter-Title"] = "StudioCLI"
        };
        return SendOpenAiCompatibleWithToolsAsync(endpoint, resolvedModel, messages, tools, ApiKey, headers, ct);
    }
}
