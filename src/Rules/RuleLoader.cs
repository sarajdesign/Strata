using System.Text.RegularExpressions;

namespace Studio.Rules;

public static class RuleLoader
{
    private static List<RuleRecord>? _cache;
    private static string _rulesDir = string.Empty;

    public static string RulesDirectory =>
        Path.Combine(ProjectWorkspace.RootDirectory, ".studio", "rules");

    public static IReadOnlyList<RuleRecord> LoadAll()
    {
        string dir = RulesDirectory;
        if (_cache is not null && dir == _rulesDir)
            return _cache;

        _rulesDir = dir;
        _cache = [];

        if (!Directory.Exists(dir))
            return _cache;

        _cache = Directory.GetFiles(dir, "*.md")
            .AsParallel()
            .Select(file => ParseRuleFile(file))
            .Where(r => r is not null)
            .Cast<RuleRecord>()
            .ToList();

        return _cache;
    }

    public static void Invalidate() => _cache = null;

    private static RuleRecord? ParseRuleFile(string filePath)
    {
        string text = File.ReadAllText(filePath);

        if (!text.StartsWith("---"))
            return null;

        int endIndex = text.IndexOf("---", 3, StringComparison.Ordinal);
        if (endIndex < 0)
            return null;

        string frontmatter = text[3..endIndex].Trim();
        string content = text[(endIndex + 3)..].Trim();

        string name = Path.GetFileNameWithoutExtension(filePath);
        string description = "";
        var targets = new List<string>();
        int priority = 0;
        var inherits = new List<string>();
        var overrides = new List<string>();
        var tags = new List<string>();

        foreach (string line in frontmatter.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("name:", StringComparison.OrdinalIgnoreCase))
                name = trimmed["name:".Length..].Trim().Trim('"');
            else if (trimmed.StartsWith("description:", StringComparison.OrdinalIgnoreCase))
                description = trimmed["description:".Length..].Trim().Trim('"');
            else if (trimmed.StartsWith("targets:", StringComparison.OrdinalIgnoreCase))
                targets = ParseList(trimmed["targets:".Length..]);
            else if (trimmed.StartsWith("priority:", StringComparison.OrdinalIgnoreCase))
                int.TryParse(trimmed["priority:".Length..].Trim(), out priority);
            else if (trimmed.StartsWith("inherits:", StringComparison.OrdinalIgnoreCase))
                inherits = ParseList(trimmed["inherits:".Length..]);
            else if (trimmed.StartsWith("overrides:", StringComparison.OrdinalIgnoreCase))
                overrides = ParseList(trimmed["overrides:".Length..]);
            else if (trimmed.StartsWith("tags:", StringComparison.OrdinalIgnoreCase))
                tags = ParseList(trimmed["tags:".Length..]);
        }

        return new RuleRecord(filePath, name, description, targets, priority, inherits, overrides, tags, content);
    }

    internal static List<string> ParseList(string value)
    {
        value = value.Trim();
        if (value.StartsWith('[') && value.EndsWith(']'))
            value = value[1..^1];

        return value.Split(',')
            .Select(s => s.Trim().Trim('"'))
            .Where(s => s.Length > 0)
            .ToList();
    }
}
