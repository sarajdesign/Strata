using Studio.Indexer;

namespace Studio.Skills;

public static class SkillLoader
{
    public static string SkillsDirectory =>
        Path.Combine(ProjectWorkspace.RootDirectory, ".studio", "skills");

    public static IReadOnlyList<SkillInfo> LoadAll() =>
        WorkspaceIndex.Instance.GetSkills();

    public static void Invalidate() =>
        WorkspaceIndex.Instance.Invalidate("skills");

    internal static SkillInfo? ParseSkillFile(string filePath, SkillSourceType sourceType)
    {
        string text = File.ReadAllText(filePath);

        if (!text.StartsWith("---"))
            return null;

        int endIndex = text.IndexOf("---", 3, StringComparison.Ordinal);
        if (endIndex < 0)
            return null;

        string frontmatter = text[3..endIndex].Trim();
        string content = text[(endIndex + 3)..].Trim();

        string name = sourceType == SkillSourceType.Directory
            ? Path.GetFileName(Path.GetDirectoryName(filePath))!
            : Path.GetFileNameWithoutExtension(filePath);
        string description = "";
        var targets = new List<string>();
        var tags = new List<string>();
        string? whenToUse = null;
        string? allowedTools = null;
        string? dependencies = null;
        var extraMetadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        string currentKey = "";
        var currentValueParts = new List<string>();
        bool inMultiLine = false;
        string[] knownKeys = ["name", "description", "targets", "tags",
                              "when_to_use", "allowed_tools", "dependencies"];

        void Flush()
        {
            if (currentKey.Length == 0 || currentValueParts.Count == 0) return;
            string value = string.Join("\n", currentValueParts).Trim();
            if (value.Length == 0) return;

            if (currentKey.Equals("name", StringComparison.OrdinalIgnoreCase))
                name = value.Trim('"');
            else if (currentKey.Equals("description", StringComparison.OrdinalIgnoreCase))
                description = value.Trim('"');
            else if (currentKey.Equals("targets", StringComparison.OrdinalIgnoreCase))
                targets = ParseList(value);
            else if (currentKey.Equals("tags", StringComparison.OrdinalIgnoreCase))
                tags = ParseList(value);
            else if (currentKey.Equals("when_to_use", StringComparison.OrdinalIgnoreCase))
                whenToUse = value;
            else if (currentKey.Equals("allowed_tools", StringComparison.OrdinalIgnoreCase))
                allowedTools = value;
            else if (currentKey.Equals("dependencies", StringComparison.OrdinalIgnoreCase))
                dependencies = value;
            else
                extraMetadata[currentKey] = value;

            currentKey = "";
            currentValueParts.Clear();
            inMultiLine = false;
        }

        foreach (string line in frontmatter.Split('\n'))
        {
            string trimmed = line.TrimEnd();

            if (trimmed.Length == 0) continue;

            if (inMultiLine)
            {
                if (trimmed.StartsWith("  ") || trimmed.StartsWith("\t"))
                {
                    currentValueParts.Add(trimmed.TrimStart());
                    continue;
                }

                Flush();
            }

            int colonIndex = trimmed.IndexOf(':');
            if (colonIndex < 0) continue;

            string key = trimmed[..colonIndex].Trim();
            string rest = trimmed[(colonIndex + 1)..];

            bool isKnown = knownKeys.Contains(key, StringComparer.OrdinalIgnoreCase);

            if (rest.TrimStart().StartsWith('|'))
            {
                Flush();
                currentKey = key;
                inMultiLine = true;
                continue;
            }

            currentKey = key;
            currentValueParts.Clear();
            currentValueParts.Add(isKnown ? rest.Trim().Trim('"') : rest.Trim());
            inMultiLine = false;
            Flush();
        }

        Flush();

        return new SkillInfo(filePath, name, description, targets, tags, content, sourceType,
                             whenToUse, allowedTools, dependencies, extraMetadata);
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
