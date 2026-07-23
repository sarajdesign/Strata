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
        => SendOpenAiCompatibleAsync(DefaultEndpoint, model ?? "default", systemPrompt, userMessage, ct);
}
