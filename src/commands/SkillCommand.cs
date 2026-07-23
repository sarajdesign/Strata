using Studio.Providers;
using Studio.Skills;
using System.Text.RegularExpressions;

namespace Studio.Commands;

public sealed class SkillCommand : ICommand
{
    public string Name => "skill";

    public bool Execute(string[] args)
    {
        if (args.Length == 0 || args[0].Equals("list", StringComparison.OrdinalIgnoreCase))
            return ListSkills();

        if (args[0].Equals("view", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return ViewSkill(string.Join(' ', args.Skip(1)));

        if (args[0].Equals("validate", StringComparison.OrdinalIgnoreCase))
            return ValidateSkills();

        if (args[0].Equals("discover", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return DiscoverSkills(string.Join(' ', args.Skip(1)));

        if (args[0].Equals("install", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return InstallSkill(string.Join(' ', args.Skip(1)));

        Console.WriteLine("Usage: skill [list|view <name>|validate|discover <query>|install <package>]");
        return true;
    }

    private static bool ListSkills()
    {
        var skills = SkillLoader.LoadAll();

        Console.WriteLine("Skills");
        Console.WriteLine("------");

        if (skills.Count == 0)
        {
            Console.WriteLine("No skills found.");
            Console.WriteLine($"Place .md skill files in {Path.Combine(".studio", "skills")}");
            return true;
        }

        int nameWidth = Math.Max(skills.Max(s => s.Name.Length), "Name".Length);
        int targetWidth = Math.Max(skills.Max(s => FormatList(s.Targets).Length), "Targets".Length);
        int tagWidth = Math.Max(skills.Max(s => FormatList(s.Tags).Length), "Tags".Length);

        string fmt = $" {{0,-{nameWidth}}}  {{1,-{targetWidth}}}  {{2,-{tagWidth}}}  {{3}}";
        Console.WriteLine(string.Format(fmt, "Name", "Targets", "Tags", "Description"));
        Console.WriteLine(string.Format(fmt, new string('-', nameWidth), new string('-', targetWidth), new string('-', tagWidth), new string('-', 40)));

        foreach (var skill in skills.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase))
        {
            string type = skill.SourceType == SkillSourceType.Directory ? "(dir) " : "";
            string targets = FormatList(skill.Targets);
            string tags = FormatList(skill.Tags);
            string desc = skill.Description.Length > 37
                ? skill.Description[..37] + "..."
                : skill.Description;
            Console.WriteLine(string.Format(fmt, type + skill.Name, targets, tags, desc));
        }

        return true;
    }

    private static bool ViewSkill(string name)
    {
        var skills = SkillLoader.LoadAll();
        var skill = skills.FirstOrDefault(s =>
            s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (skill is null)
        {
            Console.WriteLine($"Skill '{name}' not found.");
            return true;
        }

        Console.WriteLine($"Name        : {skill.Name}");
        Console.WriteLine($"Description : {skill.Description}");
        Console.WriteLine($"Targets     : {FormatList(skill.Targets)}");
        Console.WriteLine($"Tags        : {FormatList(skill.Tags)}");
        Console.WriteLine($"Source      : {(skill.SourceType == SkillSourceType.Directory ? "Directory (SKILL.md)" : "Flat file")}");
        Console.WriteLine($"Path        : {skill.FilePath}");

        if (skill.WhenToUse is not null)
            Console.WriteLine($"When To Use : {skill.WhenToUse}");
        if (skill.AllowedTools is not null)
            Console.WriteLine($"Allowed Tools : {skill.AllowedTools}");
        if (skill.Dependencies is not null)
            Console.WriteLine($"Dependencies : {skill.Dependencies}");

        foreach (var kv in skill.ExtraMetadata)
            Console.WriteLine($"{kv.Key} : {kv.Value}");

        return true;
    }

    private static bool ValidateSkills()
    {
        string dir = SkillLoader.SkillsDirectory;

        if (!Directory.Exists(dir))
        {
            Console.WriteLine("No skills directory found.");
            return true;
        }

        var passes = new List<string>();
        var warnings = new List<string>();
        var errors = new List<string>();

        string[] flatFiles = Directory.GetFiles(dir, "*.md");
        string[] dirs = Directory.GetDirectories(dir);

        if (flatFiles.Length == 0 && dirs.Length == 0)
        {
            Console.WriteLine("No skills found.");
            return true;
        }

        foreach (string file in flatFiles)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            var issues = ValidateFile(file, SkillSourceType.Flat);
            Report(issues, name, passes, warnings, errors);
        }

        foreach (string subDir in dirs)
        {
            string dirName = Path.GetFileName(subDir);
            string skillMd = Path.Combine(subDir, "SKILL.md");

            if (File.Exists(skillMd))
            {
                var issues = ValidateFile(skillMd, SkillSourceType.Directory);
                Report(issues, dirName, passes, warnings, errors);
            }
            else
            {
                warnings.Add($"{dirName}: Directory exists but no SKILL.md found inside.");
            }
        }

        Console.WriteLine($"\nValidation complete: {passes.Count} passed, {warnings.Count} warnings, {errors.Count} errors\n");

        if (passes.Count > 0)
        {
            Console.WriteLine("--- Passed ---");
            foreach (string p in passes)
                Console.WriteLine($"  [PASS] {p}");
        }

        if (warnings.Count > 0)
        {
            Console.WriteLine("\n--- Warnings ---");
            foreach (string w in warnings)
                Console.WriteLine($"  [WARN] {w}");
        }

        if (errors.Count > 0)
        {
            Console.WriteLine("\n--- Errors ---");
            foreach (string e in errors)
                Console.WriteLine($"  [ERR]  {e}");
        }

        return errors.Count == 0;
    }

    private static List<string> ValidateFile(string filePath, SkillSourceType sourceType)
    {
        var issues = new List<string>();
        string text;

        try
        {
            text = File.ReadAllText(filePath);
        }
        catch (Exception ex)
        {
            issues.Add($"Cannot read file: {ex.Message}");
            return issues;
        }

        if (!text.StartsWith("---"))
        {
            issues.Add("Missing frontmatter (must start with ---)");
            return issues;
        }

        int endIndex = text.IndexOf("---", 3, StringComparison.Ordinal);
        if (endIndex < 0)
        {
            issues.Add("Unclosed frontmatter (no closing --- found)");
            return issues;
        }

        string frontmatter = text[3..endIndex].Trim();
        string content = text[(endIndex + 3)..].Trim();

        if (content.Length == 0)
            issues.Add("Skill content is empty");

        string expectedName = sourceType == SkillSourceType.Directory
            ? Path.GetFileName(Path.GetDirectoryName(filePath))!
            : Path.GetFileNameWithoutExtension(filePath);

        string? name = null;
        string? description = null;

        foreach (string line in frontmatter.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("name:", StringComparison.OrdinalIgnoreCase))
            {
                name = trimmed["name:".Length..].Trim().Trim('"');
                if (!Regex.IsMatch(name, @"^[a-z0-9][a-z0-9-]*$"))
                    issues.Add($"Name '{name}' should be kebab-case (lowercase letters, digits, hyphens)");
            }
            else if (trimmed.StartsWith("description:", StringComparison.OrdinalIgnoreCase))
            {
                description = trimmed["description:".Length..].Trim().Trim('"');
                if (description.Length == 0)
                    issues.Add("Description is empty");
                else if (description.Length > 1024)
                    issues.Add($"Description is {description.Length} chars (max 1024)");
            }
            else if (trimmed.StartsWith("targets:", StringComparison.OrdinalIgnoreCase))
            {
                var targets = SkillLoader.ParseList(trimmed["targets:".Length..]);
                for (int i = 0; i < targets.Count; i++)
                {
                    if (!Regex.IsMatch(targets[i], @"^[a-z0-9][a-z0-9-]*$"))
                        issues.Add($"Target '{targets[i]}' should be kebab-case");
                }
            }
            else if (trimmed.StartsWith("tags:", StringComparison.OrdinalIgnoreCase))
            {
                var tags = SkillLoader.ParseList(trimmed["tags:".Length..]);
                for (int i = 0; i < tags.Count; i++)
                {
                    if (!Regex.IsMatch(tags[i], @"^[a-z0-9][a-z0-9-]*$"))
                        issues.Add($"Tag '{tags[i]}' should be kebab-case");
                }
            }
        }

        if (name is null)
        {
            if (sourceType == SkillSourceType.Directory)
                name = expectedName;
            else
                issues.Add("Missing 'name' in frontmatter");
        }

        if (name is not null && sourceType == SkillSourceType.Flat && name != expectedName)
            issues.Add($"Frontmatter name '{name}' differs from filename '{expectedName}'");

        if (name is not null && sourceType == SkillSourceType.Directory && name != expectedName)
            issues.Add($"Frontmatter name '{name}' differs from directory name '{expectedName}'");

        if (description is null)
            issues.Add("Missing 'description' in frontmatter");

        return issues;
    }

    private static void Report(List<string> issues, string label,
        List<string> passes, List<string> warnings, List<string> errors)
    {
        if (issues.Count == 0)
        {
            passes.Add(label);
            return;
        }

        foreach (string issue in issues)
            errors.Add($"{label}: {issue}");
    }

    private static bool DiscoverSkills(string query)
    {
        Console.WriteLine($"Searching skills.sh for '{query}'...");
        var results = SkillDiscoverer.Search(query);

        if (results.Count == 0)
        {
            Console.WriteLine("No skills found.");
            return true;
        }

        Console.WriteLine($"\nFound {results.Count} skills:\n");

        for (int i = 0; i < results.Count; i++)
        {
            var s = results[i];
            string desc = s.Description.Length > 50 ? s.Description[..50] + "..." : s.Description;
            Console.WriteLine($"  {i}. {s.Package} ({s.Installs} installs)");
            if (!string.IsNullOrWhiteSpace(desc))
                Console.WriteLine($"     {desc}");
        }

        Console.WriteLine("\nEnter a number to install, or press Enter to cancel.");
        Console.Write("Install > ");

        string? input = ConsoleInput.ReadLineOrAbort();
        if (input is null || string.IsNullOrWhiteSpace(input.Trim()))
            return true;

        if (int.TryParse(input.Trim(), out int index) && index >= 0 && index < results.Count)
        {
            var selected = results[index];
            Console.WriteLine($"Installing {selected.Package}...");
            if (SkillDiscoverer.InstallAndImport(selected))
            {
                Console.WriteLine($"Installed skill '{selected.Name}'.");
                SkillLoader.Invalidate();
            }
            else
            {
                Console.WriteLine("Failed to install skill.");
            }
        }

        return true;
    }

    private static bool InstallSkill(string package)
    {
        Console.WriteLine($"Installing {package}...");
        var skill = new DiscoveredSkill(package, package.Contains('@') ? package.Split('@')[1] : package, "", 0);
        if (SkillDiscoverer.InstallAndImport(skill))
        {
            Console.WriteLine($"Installed skill '{skill.Name}'.");
            SkillLoader.Invalidate();
        }
        else
        {
            Console.WriteLine("Failed to install skill.");
        }
        return true;
    }

    private static string FormatList(List<string> items) =>
        items.Count > 0 ? string.Join(", ", items) : "(any)";
}
