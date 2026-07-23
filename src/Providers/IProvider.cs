using Studio.Tools;

namespace Studio.Providers;

public interface IProvider
{
    string Name { get; }
    ProviderType Type { get; }
    string DisplayName { get; }
    string? ApiKey { get; }
    string DefaultEndpoint { get; }
    string? DefaultModel { get; }
    bool IsConfigured { get; }
    ProviderCapabilities Capabilities { get; }
    Task<string> ChatAsync(string systemPrompt, string userMessage, string? model = null, CancellationToken ct = default);
    Task<ChatResponse> ChatAsync(List<ChatMessage> messages, string? model, List<ToolDefinition>? tools, CancellationToken ct);
}
