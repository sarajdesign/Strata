using Studio.Tools;

namespace Studio.Providers;

public class OpenAiProvider : ProviderBase
{
    public override string Name => "openai";
    public override ProviderType Type => ProviderType.OpenAI;
    public override string DisplayName => "OpenAI";
    public override string DefaultEndpoint => "https://api.openai.com/v1/chat/completions";
    public override string? DefaultModel => "gpt-4o";
    public override ProviderCapabilities Capabilities => new(SupportsStreaming: true, SupportsFunctionCalling: true, SupportsVision: true, MaxContextLength: 128000);

    public override Task<string> ChatAsync(string systemPrompt, string userMessage, string? model, CancellationToken ct)
        => SendOpenAiCompatibleAsync(DefaultEndpoint, model ?? DefaultModel ?? "gpt-4o", systemPrompt, userMessage, ct);

    public override Task<ChatResponse> ChatAsync(List<ChatMessage> messages, string? model, List<ToolDefinition>? tools, CancellationToken ct)
    {
        string resolvedModel = model ?? DefaultModel ?? "gpt-4o";
        return SendOpenAiCompatibleWithToolsAsync(DefaultEndpoint, resolvedModel, messages, tools, ApiKey, null, ct);
    }
}
