using System.Text.RegularExpressions;

namespace Studio.Skills;

public static class SkillReconciler
{
    private static readonly (Regex Pattern, string Replacement)[] Rules =
    [
        // Block interactive scaffolding commands
        (new Regex(@"npx\s+(create|init)\s+(\S+)", RegexOptions.IgnoreCase),
         "[BLOCKED in StudioCLI — use `scaffold` command instead]"),

        (new Regex(@"npm\s+create\s+(\S+)", RegexOptions.IgnoreCase),
         "[BLOCKED in StudioCLI — use `scaffold` command instead]"),

        (new Regex(@"npm\s+init(\s|$)", RegexOptions.IgnoreCase),
         "[BLOCKED in StudioCLI — use `npm init -y` for Node projects or `scaffold` for templates]"),

        (new Regex(@"yarn\s+create\s+(\S+)", RegexOptions.IgnoreCase),
         "[BLOCKED in StudioCLI — use `scaffold` command instead]"),

        (new Regex(@"pnpm\s+create\s+(\S+)", RegexOptions.IgnoreCase),
         "[BLOCKED in StudioCLI — use `scaffold` command instead]"),

        (new Regex(@"bun\s+create\s+(\S+)", RegexOptions.IgnoreCase),
         "[BLOCKED in StudioCLI — use `scaffold` command instead]"),

        // HyperFrames CLI — not applicable to StudioCLI
        (new Regex(@"npx\s+hyperframes\s+\S+[^\n]*", RegexOptions.IgnoreCase),
         "[Not applicable in StudioCLI — removed]"),

        // Block global installs that hang
        (new Regex(@"npm\s+install\s+-g\s+", RegexOptions.IgnoreCase),
         "[BLOCKED in StudioCLI — global installs hang in this environment]"),

        // Figma REST token auth — handled by StudioCLI relay
        (new Regex(@"FIGMA_TOKEN[^}]*", RegexOptions.IgnoreCase),
         "Note: StudioCLI uses its own Figma relay plugin — FIGMA_TOKEN not needed for component generation"),

        // npx skills add — skills installed via install_skill tool instead
        (new Regex(@"npx\s+skills\s+add[^\n]*", RegexOptions.IgnoreCase),
         "[BLOCKED in StudioCLI — use `install_skill` tool instead]"),
    ];

    public static void ReconcileAll()
    {
        string dir = SkillLoader.SkillsDirectory;
        if (!Directory.Exists(dir))
            return;

        var allFiles = new List<string>();
        allFiles.AddRange(Directory.GetFiles(dir, "*.md"));
        allFiles.AddRange(Directory.GetDirectories(dir)
            .Select(d => Path.Combine(d, "SKILL.md"))
            .Where(File.Exists));

        Parallel.ForEach(allFiles, Reconcile);
    }

    public static void Reconcile(string skillFile)
    {
        if (!File.Exists(skillFile))
            return;

        string original = File.ReadAllText(skillFile);
        string content = original;

        var conflicts = new List<string>();

        foreach (var (pattern, replacement) in Rules)
        {
            if (pattern.IsMatch(content))
            {
                string match = pattern.Match(content).Value;
                if (match.Length > 80)
                    match = match[..77] + "...";
                conflicts.Add($"  - `{match}` → {replacement}");
                content = pattern.Replace(content, $"> **StudioCLI:** {replacement}  ");
            }
        }

        if (content == original)
            return;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("> **StudioCLI Compatibility Notice** — The following instructions in this skill were automatically");
        sb.AppendLine("> adjusted to align with StudioCLI's non-interactive environment and built-in tools.");
        sb.AppendLine("> The agent will see these adjustments and follow the StudioCLI equivalents instead.");
        sb.AppendLine();

        foreach (var conflict in conflicts)
        {
            sb.AppendLine(conflict);
        }

        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        WriteFile(skillFile, sb.ToString() + content);
    }

    private static void WriteFile(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(path, content);
    }
}
