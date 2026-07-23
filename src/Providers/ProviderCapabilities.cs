namespace Studio.Providers;

public sealed record ProviderCapabilities(
    bool SupportsStreaming = false,
    bool SupportsFunctionCalling = false,
    bool SupportsVision = false,
    int? MaxContextLength = null)
{
    public static readonly ProviderCapabilities None = new();
}
