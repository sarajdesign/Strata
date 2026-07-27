using Studio.Indexer;

namespace Studio.Prompts;

public sealed class PromptTemplate
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Variables { get; set; } = [];
    public string Body { get; set; } = "";
}

public static class PromptStore
{
    private static string StoreDir =>
        Path.Combine(Environment.CurrentDirectory, ".studio", "prompts");

    public static void EnsureDir() => Directory.CreateDirectory(StoreDir);

    public static List<PromptTemplate> List()
    {
        EnsureDir();
        var templates = new List<PromptTemplate>();
        foreach (string file in Directory.GetFiles(StoreDir, "*.md"))
        {
            var t = LoadFromFile(file);
            if (t is not null) templates.Add(t);
        }
        return templates.OrderBy(t => t.Name).ToList();
    }

    public static PromptTemplate? Get(string name)
    {
        string path = Path.Combine(StoreDir, $"{name}.md");
        if (!File.Exists(path)) return null;
        return LoadFromFile(path);
    }

    public static void Save(PromptTemplate template)
    {
        EnsureDir();
        string frontmatter = $"---\nname: {template.Name}\n";
        if (!string.IsNullOrWhiteSpace(template.Description))
            frontmatter += $"description: {template.Description}\n";
        if (template.Variables.Count > 0)
            frontmatter += $"variables: {string.Join(", ", template.Variables)}\n";
        frontmatter += "---\n\n";
        string content = frontmatter + template.Body;
        File.WriteAllText(Path.Combine(StoreDir, $"{template.Name}.md"), content);
        WorkspaceIndex.Instance.Invalidate("prompts");
    }

    public static bool Delete(string name)
    {
        string path = Path.Combine(StoreDir, $"{name}.md");
        if (!File.Exists(path)) return false;
        File.Delete(path);
        WorkspaceIndex.Instance.Invalidate("prompts");
        return true;
    }

    public static string Render(PromptTemplate template, Dictionary<string, string> variables)
    {
        string result = template.Body;
        foreach (var kv in variables)
            result = result.Replace("{{" + kv.Key + "}}", kv.Value);
        return result;
    }

    internal static PromptTemplate? LoadFromFile(string path)
    {
        string text = File.ReadAllText(path);
        if (!text.StartsWith("---")) return null;
        int endIndex = text.IndexOf("---", 3, StringComparison.Ordinal);
        if (endIndex < 0) return null;

        string frontmatter = text[3..endIndex].Trim();
        string body = text[(endIndex + 3)..].Trim();

        var t = new PromptTemplate
        {
            Name = Path.GetFileNameWithoutExtension(path),
            Body = body
        };

        foreach (string line in frontmatter.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = line.IndexOf(':');
            if (colon < 0) continue;
            string key = line[..colon].Trim().ToLowerInvariant();
            string value = line[(colon + 1)..].Trim();

            switch (key)
            {
                case "name":
                    t.Name = value;
                    break;
                case "description":
                    t.Description = value;
                    break;
                case "variables":
                    t.Variables = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                    break;
            }
        }

        return t;
    }

    public static string CreateFromContent(string name, string content)
    {
        EnsureDir();
        string path = Path.Combine(StoreDir, $"{name}.md");
        File.WriteAllText(path, $"---\nname: {name}\n---\n\n{content}");
        WorkspaceIndex.Instance.Invalidate("prompts");
        return path;
    }
}
