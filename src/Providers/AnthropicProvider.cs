using Studio.Tools;

namespace Studio.Providers;

public class AnthropicProvider : ProviderBase
{
    public override string Name => "anthropic";
    public override ProviderType Type => ProviderType.Anthropic;
    public override string DisplayName => "Anthropic";
    public override string DefaultEndpoint => "https://api.anthropic.com/v1/messages";
    public override string? DefaultModel => "claude-sonnet-4-20250514";
    public override ProviderCapabilities Capabilities => new(SupportsStreaming: true, SupportsFunctionCalling: true, SupportsVision: true, MaxContextLength: 200000);

    public override Task<string> ChatAsync(string systemPrompt, string userMessage, string? model, CancellationToken ct)
        => SendAnthropicAsync(DefaultEndpoint, model ?? DefaultModel ?? "claude-sonnet-4-20250514", systemPrompt, userMessage, ct);

    public override Task<ChatResponse> ChatAsync(List<ChatMessage> messages, string? model, List<ToolDefinition>? tools, CancellationToken ct)
    {
        string resolvedModel = model ?? DefaultModel ?? "claude-sonnet-4-20250514";
        return SendAnthropicWithToolsAsync(DefaultEndpoint, resolvedModel, messages, tools, ct);
    }
}
