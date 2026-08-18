using System.Text;
using System.Text.Json;

namespace Studio.Figma;

public static class DesignCache
{
    private const int MaxIndexLines = 250;
    private const int DefaultLookupChars = 6000;

    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true
    };

    public static string CachePath => Path.Combine(
        ProjectWorkspace.SelectedProjectDirectory ?? ProjectWorkspace.RootDirectory,
        ".studio",
        "design-cache.json");

    public static bool Exists => File.Exists(CachePath);

    public static string Store(string designContextJson)
    {
        using var doc = JsonDocument.Parse(designContextJson);
        var root = doc.RootElement;

        var sb = new StringBuilder();
        sb.AppendLine("{");

        if (root.TryGetProperty("nodes", out var nodes) && nodes.ValueKind == JsonValueKind.Array)
        {
            sb.AppendLine("  \"nodes\": [");
            bool first = true;
            foreach (var node in nodes.EnumerateArray())
            {
                if (!first) sb.AppendLine(",");
                sb.Append(Reindent(JsonSerializer.Serialize(node, Indented), 4));
                first = false;
            }
            sb.AppendLine();
            sb.AppendLine("  ],");
        }

        if (root.TryGetProperty("sectionPlan", out var sectionPlan))
        {
            sb.Append("  \"sectionPlan\": ");
            sb.Append(Reindent(JsonSerializer.Serialize(sectionPlan, Indented), 2).TrimEnd());
            sb.AppendLine(",");
        }

        if (root.TryGetProperty("globalVars", out var globalVars))
        {
            sb.Append("  \"globalVars\": ");
            sb.Append(Reindent(JsonSerializer.Serialize(globalVars, Indented), 2).TrimEnd());
            sb.AppendLine(",");
        }

        if (root.TryGetProperty("metrics", out var metrics))
        {
            sb.Append("  \"metrics\": ");
            sb.Append(Reindent(JsonSerializer.Serialize(metrics, Indented), 2).TrimEnd());
            sb.AppendLine();
        }

        sb.AppendLine("}");

        string dir = Path.GetDirectoryName(CachePath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(CachePath, sb.ToString());
        return BuildSnapshot(root, sb.Length);
    }

    public static string Lookup(string nodeName, int maxChars = DefaultLookupChars)
    {
        if (string.IsNullOrWhiteSpace(nodeName))
            return "ERROR: nodeName is required. e.g. design_lookup nodeName=\"Header\".";

        if (!Exists)
            return "ERROR: No design cache file. Call figma_get_design first to cache the design.";

        using var doc = JsonDocument.Parse(File.ReadAllText(CachePath));
        var root = doc.RootElement;

        if (nodeName == "globalVars" || nodeName == "sectionPlan" || nodeName == "metrics" || nodeName == "nodes")
        {
            if (!root.TryGetProperty(nodeName, out var element) || element.ValueKind == JsonValueKind.Null)
                return $"ERROR: '{nodeName}' is not present in the cached design.";
            return SerializeSlice(element, maxChars);
        }

        var matches = new List<(JsonElement Element, string Parent)>();
        if (root.TryGetProperty("nodes", out var nodes) && nodes.ValueKind == JsonValueKind.Array)
        {
            foreach (var top in nodes.EnumerateArray())
                CollectByName(top, nodeName, "root", matches);
        }

        if (matches.Count == 0)
            return $"No node named '{nodeName}' in the design cache. Use design_lookup nodeName=\"globalVars\" / \"sectionPlan\" / \"metrics\", or browse top-level nodes: {ListTopLevel(root)}";

        if (matches.Count == 1)
            return SerializeSlice(matches[0].Element, maxChars);

        var sb = new StringBuilder();
        sb.AppendLine($"Found {matches.Count} nodes named '{nodeName}'. Disambiguate by fetching a parent, or request a more specific name:");
        int shown = 0;
        foreach (var (element, parent) in matches)
        {
            if (shown++ >= 20) { sb.AppendLine($"  ... and {matches.Count - shown + 1} more"); break; }
            string id = element.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "?" : "?";
            sb.AppendLine($"  - '{nodeName}' (id={id}, under '{parent}')");
        }
        return sb.ToString();
    }

    public static string Clear()
    {
        if (!Exists)
            return "design_cache_clear: no cached design file to delete.";
        File.Delete(CachePath);
        return "design_cache_clear: cached design deleted. Call figma_get_design again if you need to re-cache.";
    }

    private static string BuildSnapshot(JsonElement root, int fileChars)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Design cached to: {CachePath}");
        sb.AppendLine($"Cache size: {fileChars} chars.");

        if (root.TryGetProperty("metrics", out var metrics) && metrics.ValueKind == JsonValueKind.Object)
        {
            var parts = new List<string>();
            foreach (var prop in metrics.EnumerateObject())
                parts.Add($"{prop.Name}={prop.Value.ToOmittedString()}");
            sb.AppendLine($"Metrics: {string.Join(", ", parts)}");
        }

        if (root.TryGetProperty("sectionPlan", out var plan) && plan.ValueKind == JsonValueKind.Object
            && plan.TryGetProperty("sections", out var sections) && sections.ValueKind == JsonValueKind.Array)
        {
            sb.AppendLine("Top-level sections:");
            foreach (var sec in sections.EnumerateArray())
            {
                if (sec.ValueKind != JsonValueKind.Object) continue;
                string name = sec.TryGetProperty("name", out var n) ? n.GetString() ?? "?" : "?";
                string type = sec.TryGetProperty("type", out var t) ? t.GetString() ?? "?" : "?";
                int count = sec.TryGetProperty("childCount", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetInt32() : 0;
                sb.AppendLine($"  - {name} ({type}, {count} children)");
            }
        }

        sb.AppendLine("Node tree (fetch any node's details with design_lookup nodeName=\"<name>\"):");
        int lines = 0;
        if (root.TryGetProperty("nodes", out var nodes) && nodes.ValueKind == JsonValueKind.Array)
        {
            foreach (var top in nodes.EnumerateArray())
                AppendTree(top, 2, sb, ref lines);
        }

        if (lines >= MaxIndexLines)
            sb.AppendLine("  ... (tree truncated; call design_lookup nodeName=\"<name>\" to explore deeper)");

        sb.AppendLine("Design inspection:");
        sb.AppendLine("  - design_lookup nodeName=\"Header\"      → fetch that node's full subtree");
        sb.AppendLine("  - design_lookup nodeName=\"globalVars\"   → fetch deduped styles (fills/effects)");
        sb.AppendLine("  - design_lookup nodeName=\"sectionPlan\" / \"metrics\"");
        sb.AppendLine("Note: never use the read tool on the cache file — it is large. Always use design_lookup.");
        sb.AppendLine("VISIBILITY RULE: any entry with \"visible\": false is HIDDEN in Figma (node, paint/fill, stroke, or effect) and must be EXCLUDED when translating to code. For fills, paint layers stack bottom-to-top in array order — when one fill is hidden, use only the visible one(s).");

        return sb.ToString();
    }

    private static void AppendTree(JsonElement node, int indent, StringBuilder sb, ref int lines)
    {
        if (lines >= MaxIndexLines) return;
        lines++;

        string name = node.TryGetProperty("name", out var n) ? n.GetString() ?? "?" : "?";
        string type = node.TryGetProperty("type", out var t) ? t.GetString() ?? "?" : "?";
        int children = node.TryGetProperty("children", out var ch) && ch.ValueKind == JsonValueKind.Array ? ch.GetArrayLength() : 0;
        string visible = node.TryGetProperty("visible", out var v) && v.ValueKind == JsonValueKind.False ? " (hidden)" : "";

        sb.AppendLine($"{new string(' ', indent)}- {name} :: {type}{visible}{(children > 0 ? $" ({children} children)" : "")}");

        if (node.TryGetProperty("children", out var childArray) && childArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in childArray.EnumerateArray())
                AppendTree(child, indent + 2, sb, ref lines);
        }
    }

    private static void CollectByName(JsonElement node, string name, string parent, List<(JsonElement, string)> matches)
    {
        string nodeName = node.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
        if (string.Equals(nodeName, name, StringComparison.OrdinalIgnoreCase))
            matches.Add((node, parent));

        if (node.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
                CollectByName(child, name, nodeName.Length > 0 ? nodeName : parent, matches);
        }
    }

    private static string SerializeSlice(JsonElement element, int maxChars)
    {
        string json = JsonSerializer.Serialize(element, Indented);
        if (json.Length <= maxChars)
            return json;

        var sb = new StringBuilder(json[..maxChars]);
        sb.AppendLine();
        sb.AppendLine($"<truncated: subtree is {json.Length} chars, showing first {maxChars}.>");
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            sb.AppendLine("Direct children you can fetch individually (design_lookup nodeName=\"<name>\"):");
            foreach (var child in children.EnumerateArray())
            {
                string name = child.TryGetProperty("name", out var n) ? n.GetString() ?? "?" : "?";
                string type = child.TryGetProperty("type", out var t) ? t.GetString() ?? "?" : "?";
                sb.AppendLine($"  - {name} :: {type}");
            }
        }
        return sb.ToString();
    }

    private static string ListTopLevel(JsonElement root)
    {
        if (!root.TryGetProperty("nodes", out var nodes) || nodes.ValueKind != JsonValueKind.Array)
            return "(none)";
        var names = new List<string>();
        foreach (var top in nodes.EnumerateArray())
        {
            if (top.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String)
                names.Add($"\"{n.GetString()}\"");
        }
        return names.Count > 0 ? string.Join(", ", names.Take(10)) + (names.Count > 10 ? " ..." : "") : "(none)";
    }

    private static string Reindent(string json, int spaces)
    {
        var pad = new string(' ', spaces);
        var lines = json.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length > 0)
                lines[i] = pad + lines[i];
        }
        return string.Join('\n', lines);
    }
}

internal static class JsonExtensions
{
    public static string ToOmittedString(this JsonElement el)
    {
        if (el.ValueKind == JsonValueKind.String)
            return "\"" + el.GetString() + "\"";
        if (el.ValueKind == JsonValueKind.Number)
            return el.GetRawText();
        if (el.ValueKind == JsonValueKind.True)
            return "true";
        if (el.ValueKind == JsonValueKind.False)
            return "false";
        if (el.ValueKind == JsonValueKind.Array)
            return $"[{el.GetArrayLength()} items]";
        return "{}";
    }
}