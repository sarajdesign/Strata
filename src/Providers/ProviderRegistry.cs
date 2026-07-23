namespace Studio.Providers;

public static class ProviderRegistry
{
    private static readonly Dictionary<string, IProvider> _providers = new(StringComparer.OrdinalIgnoreCase);

    static ProviderRegistry()
    {
        Register(new DeepSeekProvider());
        Register(new OpenAiProvider());
        Register(new AnthropicProvider());
        Register(new GeminiProvider());
        Register(new CustomProvider());
        Register(new OpenRouterProvider());
    }

    public static void Register(IProvider provider)
    {
        _providers[provider.Name] = provider;
    }

    public static IReadOnlyList<IProvider> GetAll() => _providers.Values.ToList();

    public static IProvider? Get(string name) =>
        _providers.TryGetValue(name, out var provider) ? provider : null;

    public static string? SelectedProviderName
    {
        get
        {
            string? name = ProjectWorkspace.SelectedProvider;
            return !string.IsNullOrWhiteSpace(name) ? name : null;
        }
        set
        {
            ProjectWorkspace.SelectedProvider = value;
        }
    }

    public static IProvider? GetSelected()
    {
        string? name = SelectedProviderName;
        return name is not null && _providers.TryGetValue(name, out var provider) ? provider : null;
    }

    public static bool Select(string name)
    {
        if (!_providers.ContainsKey(name)) return false;
        SelectedProviderName = name;
        return true;
    }
}
