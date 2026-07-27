using Studio.Tools;

namespace Studio.Providers;

public class GeminiProvider : ProviderBase
{
    public override string Name => "gemini";
    public override ProviderType Type => ProviderType.Gemini;
    public override string DisplayName => "Gemini";
    public override string DefaultEndpoint => "https://generativelanguage.googleapis.com";
    public override string? DefaultModel => "gemini-2.0-flash";
    public override ProviderCapabilities Capabilities => new(SupportsStreaming: true, SupportsFunctionCalling: true, SupportsVision: true, MaxContextLength: 1048576);

    public override Task<string> ChatAsync(string systemPrompt, string userMessage, string? model, CancellationToken ct)
        => SendGeminiAsync(DefaultEndpoint, model ?? DefaultModel ?? "gemini-2.0-flash", systemPrompt, userMessage, ct);

    public override Task<ChatResponse> ChatAsync(List<ChatMessage> messages, string? model, List<ToolDefinition>? tools, CancellationToken ct)
    {
        string resolvedModel = model ?? DefaultModel ?? "gemini-2.0-flash";
        return SendGeminiWithToolsAsync(DefaultEndpoint, resolvedModel, messages, tools, ct);
    }
}
