using Studio.Tools;

namespace Studio.Providers;

public class DeepSeekProvider : ProviderBase
{
    public override string Name => "deepseek";
    public override ProviderType Type => ProviderType.DeepSeek;
    public override string DisplayName => "DeepSeek";
    public override string DefaultEndpoint => "https://api.deepseek.com/v1/chat/completions";
    public override string? DefaultModel => "deepseek-chat";
    public override ProviderCapabilities Capabilities => new(SupportsStreaming: true, SupportsFunctionCalling: true, MaxContextLength: 65536);

    public override Task<string> ChatAsync(string systemPrompt, string userMessage, string? model, CancellationToken ct)
        => SendOpenAiCompatibleAsync(DefaultEndpoint, model ?? DefaultModel ?? "deepseek-chat", systemPrompt, userMessage, ct);

    public override Task<ChatResponse> ChatAsync(List<ChatMessage> messages, string? model, List<ToolDefinition>? tools, CancellationToken ct)
    {
        string resolvedModel = model ?? DefaultModel ?? "deepseek-chat";
        return SendOpenAiCompatibleWithToolsAsync(DefaultEndpoint, resolvedModel, messages, tools, ApiKey, null, ct);
    }
}
