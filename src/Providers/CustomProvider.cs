using Studio.Tools;

namespace Studio.Providers;

public class CustomProvider : ProviderBase
{
    public override string Name => "custom";
    public override ProviderType Type => ProviderType.Custom;
    public override string DisplayName => "Custom";
    public override string DefaultEndpoint => "http://localhost:11434/v1/chat/completions";
    public override string? DefaultModel => null;
    public override ProviderCapabilities Capabilities => new(SupportsStreaming: true, SupportsFunctionCalling: true, SupportsVision: true, MaxContextLength: null);

    public override Task<string> ChatAsync(string systemPrompt, string userMessage, string? model, CancellationToken ct)
    {
        string resolvedModel = model ?? ProjectWorkspace.SelectedProviderModel ?? DefaultModel ?? "default";
        string endpoint = ProjectWorkspace.SelectedProviderEndpoint ?? DefaultEndpoint;
        return SendOpenAiCompatibleAsync(endpoint, resolvedModel, systemPrompt, userMessage, ct);
    }

    public override Task<ChatResponse> ChatAsync(List<ChatMessage> messages, string? model, List<ToolDefinition>? tools, CancellationToken ct)
    {
        string resolvedModel = model ?? ProjectWorkspace.SelectedProviderModel ?? DefaultModel ?? "default";
        string endpoint = ProjectWorkspace.SelectedProviderEndpoint ?? DefaultEndpoint;
        return SendOpenAiCompatibleWithToolsAsync(endpoint, resolvedModel, messages, tools, ApiKey, null, ct);
    }
}
