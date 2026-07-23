namespace Studio.Skills;

public static class SkillLoader
{
    private static List<SkillInfo>? _cache;
    private static string _skillsDir = string.Empty;

    private static string SkillsDirectory =>
        Path.Combine(ProjectWorkspace.RootDirectory, ".studio", "skills");

    public static IReadOnlyList<SkillInfo> LoadAll()
    {
        string dir = SkillsDirectory;
        if (_cache is not null && dir == _skillsDir)
            return _cache;

        _skillsDir = dir;
        _cache = [];

        if (!Directory.Exists(dir))
            return _cache;

        foreach (string file in Directory.GetFiles(dir, "*.md"))
        {
            var skill = ParseSkillFile(file);
            if (skill is not null)
                _cache.Add(skill);
        }

        return _cache;
    }

    public static void Invalidate() => _cache = null;

    private static SkillInfo? ParseSkillFile(string filePath)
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
            else if (trimmed.StartsWith("tags:", StringComparison.OrdinalIgnoreCase))
                tags = ParseList(trimmed["tags:".Length..]);
        }

        return new SkillInfo(filePath, name, description, targets, tags, content);
    }

    private static List<string> ParseList(string value)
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
