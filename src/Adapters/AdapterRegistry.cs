using System.Text;

namespace Studio.Adapters;

public static class AdapterRegistry
{
    private static readonly Dictionary<string, IDesignAdapter> _adapters = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(IDesignAdapter adapter)
    {
        _adapters[adapter.TargetName] = adapter;
    }

    public static IDesignAdapter? Get(string targetName)
    {
        if (_adapters.TryGetValue(targetName, out var adapter))
            return adapter;

        foreach (var a in _adapters.Values)
            if (a.Aliases.Any(a => a.Equals(targetName, StringComparison.OrdinalIgnoreCase)))
                return a;

        return null;
    }

    public static IReadOnlyList<IDesignAdapter> GetAll() => _adapters.Values.ToList();

    public static string? GetProjectTarget()
    {
        if (ProjectWorkspace.SelectedProjectDirectory is null) return null;

        string studioFile = Path.Combine(ProjectWorkspace.SelectedProjectDirectory, ".studio", "studio.json");
        if (!File.Exists(studioFile)) return null;

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(studioFile));
            if (doc.RootElement.TryGetProperty("adapter", out var a))
                return a.GetString();
            return doc.RootElement.TryGetProperty("target", out var t) ? t.GetString() : null;
        }
        catch { return null; }
    }

    public static string FormatForSystemPrompt(string? currentTarget = null)
    {
        if (_adapters.Count == 0) return "";

        var adapters = _adapters.Values;
        IDesignAdapter? primary = null;

        if (!string.IsNullOrWhiteSpace(currentTarget))
            primary = Get(currentTarget);

        var relevant = primary is not null ? new[] { primary } : adapters.ToArray();

        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine("## Available Adapters");
        sb.AppendLine(new string('-', 60));

        foreach (var adapter in relevant)
        {
            string features = string.Join(", ", adapter.SupportedFeatures);
            string aliases = adapter.Aliases.Count > 0
                ? $" (aliases: {string.Join(", ", adapter.Aliases)})"
                : "";
            sb.AppendLine($"  {adapter.DisplayName}{aliases}");
            sb.AppendLine($"    Target: {adapter.TargetName}");
            if (features.Length > 0)
                sb.AppendLine($"    Features: {features}");
        }

        sb.AppendLine();
        if (primary is not null)
            sb.Append(primary.GetSystemPromptExtension().Trim());
        else
        {
            sb.AppendLine("Call adapter_info <target> to get detailed conventions for your target platform.");
            sb.AppendLine("Or call adapter_scaffold <target> <project-name> to generate a project scaffold.");
        }

        return sb.ToString();
    }
}
