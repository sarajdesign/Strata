using Studio.Rules;

namespace Studio.Commands;

public sealed class RuleCommand : ICommand
{
    public string Name => "rule";

    public bool Execute(string[] args)
    {
        if (args.Length == 0 || args[0].Equals("list", StringComparison.OrdinalIgnoreCase))
            return ListRules();

        if (args[0].Equals("view", StringComparison.OrdinalIgnoreCase) && args.Length > 1)
            return ViewRule(string.Join(' ', args.Skip(1)));

        if (args[0].Equals("validate", StringComparison.OrdinalIgnoreCase))
            return ValidateRules();

        Console.WriteLine("Usage: rule [list|view <name>|validate]");
        return true;
    }

    private static bool ListRules()
    {
        var rules = RuleLoader.LoadAll();

        Console.WriteLine("Rules");
        Console.WriteLine("-----");

        if (rules.Count == 0)
        {
            Console.WriteLine("No rules found.");
            Console.WriteLine($"Place .md rule files in {Path.Combine(".studio", "rules")}");
            return true;
        }

        int nameWidth = Math.Max(rules.Max(r => r.Name.Length), "Name".Length);
        int targetWidth = Math.Max(rules.Max(r => FormatList(r.Targets).Length), "Targets".Length);
        int prioWidth = Math.Max(rules.Max(r => r.Priority.ToString().Length), "Pri".Length);
        int tagWidth = Math.Max(rules.Max(r => FormatList(r.Tags).Length), "Tags".Length);

        string fmt = $" {{0,-{nameWidth}}}  {{1,{prioWidth}}}  {{2,-{targetWidth}}}  {{3,-{tagWidth}}}  {{4}}";
        Console.WriteLine(string.Format(fmt, "Name", "Pri", "Targets", "Tags", "Description"));
        Console.WriteLine(string.Format(fmt, new string('-', nameWidth), new string('-', prioWidth),
            new string('-', targetWidth), new string('-', tagWidth), new string('-', 40)));

        foreach (var rule in rules.OrderByDescending(r => r.Priority).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
        {
            string targets = FormatList(rule.Targets);
            string tags = FormatList(rule.Tags);
            string desc = rule.Description.Length > 37
                ? rule.Description[..37] + "..."
                : rule.Description;
            Console.WriteLine(string.Format(fmt, rule.Name, rule.Priority, targets, tags, desc));
        }

        return true;
    }

    private static bool ViewRule(string name)
    {
        var rules = RuleLoader.LoadAll();
        var rule = rules.FirstOrDefault(r =>
            r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (rule is null)
        {
            Console.WriteLine($"Rule '{name}' not found.");
            return true;
        }

        Console.WriteLine($"Name        : {rule.Name}");
        Console.WriteLine($"Description : {rule.Description}");
        Console.WriteLine($"Priority    : {rule.Priority}");
        Console.WriteLine($"Targets     : {FormatList(rule.Targets)}");
        Console.WriteLine($"Tags        : {FormatList(rule.Tags)}");
        Console.WriteLine($"Inherits    : {FormatList(rule.Inherits)}");
        Console.WriteLine($"Overrides   : {FormatList(rule.Overrides)}");
        Console.WriteLine($"Path        : {rule.FilePath}");
        Console.WriteLine();
        Console.WriteLine(rule.Content);

        return true;
    }

    private static bool ValidateRules()
    {
        string dir = RuleLoader.RulesDirectory;

        if (!Directory.Exists(dir))
        {
            Console.WriteLine("No rules directory found.");
            return true;
        }

        if (!Directory.GetFiles(dir, "*.md").Any() && !Directory.GetDirectories(dir).Any())
        {
            Console.WriteLine("No rules found.");
            return true;
        }

        var fileIssues = new List<string>();
        var passes = new List<string>();

        foreach (string file in Directory.GetFiles(dir, "*.md"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            var issues = ValidateFile(file);
            if (issues.Count == 0)
                passes.Add(name);
            else
                fileIssues.AddRange(issues.Select(i => $"{name}: {i}"));
        }

        var (engineErrors, engineWarnings) = RuleEngine.ValidateRules();

        Console.WriteLine($"\nValidation complete: {passes.Count} passed, {engineWarnings.Count + fileIssues.Count(i => i.Contains("[WARN]"))} warnings, {engineErrors.Count + fileIssues.Count(i => !i.Contains("[WARN]"))} errors\n");

        if (passes.Count > 0)
        {
            Console.WriteLine("--- Passed ---");
            foreach (string p in passes)
                Console.WriteLine($"  [PASS] {p}");
        }

        var allWarnings = new List<string>();
        allWarnings.AddRange(engineWarnings);
        foreach (var i in fileIssues.Where(i => i.Contains("[WARN]")))
            allWarnings.Add(i);

        if (allWarnings.Count > 0)
        {
            Console.WriteLine("\n--- Warnings ---");
            foreach (string w in allWarnings)
                Console.WriteLine($"  [WARN] {w}");
        }

        var allErrors = new List<string>();
        allErrors.AddRange(engineErrors);
        foreach (var i in fileIssues.Where(i => !i.Contains("[WARN]")))
            allErrors.Add(i);

        if (allErrors.Count > 0)
        {
            Console.WriteLine("\n--- Errors ---");
            foreach (string e in allErrors)
                Console.WriteLine($"  [ERR]  {e}");
        }

        return allErrors.Count == 0;
    }

    private static List<string> ValidateFile(string filePath)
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
            issues.Add("[WARN] Rule content is empty");

        string? name = null;
        string? description = null;

        foreach (string line in frontmatter.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("name:", StringComparison.OrdinalIgnoreCase))
            {
                name = trimmed["name:".Length..].Trim().Trim('"');
            }
            else if (trimmed.StartsWith("description:", StringComparison.OrdinalIgnoreCase))
            {
                description = trimmed["description:".Length..].Trim().Trim('"');
                if (description.Length == 0)
                    issues.Add("Description is empty");
                else if (description.Length > 1024)
                    issues.Add($"Description is {description.Length} chars (max 1024)");
            }
            else if (trimmed.StartsWith("priority:", StringComparison.OrdinalIgnoreCase))
            {
                string prioStr = trimmed["priority:".Length..].Trim();
                if (int.TryParse(prioStr, out int val) && val < 0)
                    issues.Add($"Priority is negative ({val})");
                else if (!int.TryParse(prioStr, out _))
                    issues.Add($"Priority '{prioStr}' is not a valid integer");
            }
        }

        if (name is null)
            issues.Add("Missing 'name' in frontmatter");

        if (description is null)
            issues.Add("Missing 'description' in frontmatter");

        return issues;
    }

    private static string FormatList(List<string> items) =>
        items.Count > 0 ? string.Join(", ", items) : "(any)";
}
