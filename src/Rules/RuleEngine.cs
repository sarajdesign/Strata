using Studio.Logging;

namespace Studio.Rules;

public static class RuleEngine
{
    public static IReadOnlyList<RuleRecord> GetApplicableRules(string? target)
    {
        var all = RuleLoader.LoadAll();
        if (all.Count == 0 || string.IsNullOrWhiteSpace(target))
            return all;

        var matched = all.Where(r =>
            r.Targets.Count == 0 ||
            r.Targets.Any(t => t.Equals(target, StringComparison.OrdinalIgnoreCase))).ToList();

        Logger.Debug(LogCategory.Rule, $"GetApplicableRules({target}): {matched.Count}/{all.Count} matched");
        return matched;
    }

    public static IReadOnlyList<RuleRecord> BuildRuleSet(string? target)
    {
        var relevant = GetApplicableRules(target);
        if (relevant.Count == 0)
            return [];

        var resolved = ResolveInheritance(relevant);
        var overriddenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rule in resolved)
            foreach (var ov in rule.Overrides)
                overriddenNames.Add(ov);

        var filtered = resolved
            .Where(r => !overriddenNames.Contains(r.Name))
            .OrderByDescending(r => r.Priority)
            .ToList();

        Logger.Debug(LogCategory.Rule, $"BuildRuleSet({target}): {filtered.Count} rules after resolution");
        return filtered;
    }

    public static string FormatRules(IReadOnlyList<RuleRecord> rules)
    {
        if (rules.Count == 0)
            return "";

        var sb = new System.Text.StringBuilder();
        sb.AppendLine();
        sb.AppendLine("You MUST follow these rules strictly:");
        sb.AppendLine(new string('=', 40));

        foreach (var rule in rules)
        {
            sb.AppendLine($"--- {rule.Name} (priority: {rule.Priority}) ---");
            if (!string.IsNullOrWhiteSpace(rule.Description))
                sb.AppendLine(rule.Description);
            sb.AppendLine();
            sb.AppendLine(rule.Content);
            sb.AppendLine(new string('-', 40));
        }

        return sb.ToString();
    }

    public static (List<string> errors, List<string> warnings) ValidateRules()
    {
        var all = RuleLoader.LoadAll();
        var errors = new List<string>();
        var warnings = new List<string>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rule in all)
        {
            names.Add(rule.Name);

            foreach (var inherits in rule.Inherits)
            {
                if (!all.Any(r => r.Name.Equals(inherits, StringComparison.OrdinalIgnoreCase)))
                    errors.Add($"{rule.Name}: inherits '{inherits}' not found");
            }

            foreach (var overrides in rule.Overrides)
            {
                if (!all.Any(r => r.Name.Equals(overrides, StringComparison.OrdinalIgnoreCase)))
                    warnings.Add($"{rule.Name}: overrides '{overrides}' not found");
            }
        }

        foreach (var rule in all)
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var cycle = DetectCycle(rule.Name, all, visited);
            if (cycle is not null)
                errors.Add($"Circular inheritance detected: {string.Join(" -> ", cycle)}");
        }

        return (errors, warnings);
    }

    private static List<RuleRecord> ResolveInheritance(IReadOnlyList<RuleRecord> rules)
    {
        var map = rules.ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);
        var resolved = new List<RuleRecord>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rule in rules)
            resolved.Add(ResolveSingle(rule, map, visited));

        return resolved;
    }

    private static RuleRecord ResolveSingle(RuleRecord rule, Dictionary<string, RuleRecord> map, HashSet<string> visited)
    {
        if (rule.Inherits.Count == 0)
            return rule;

        visited.Add(rule.Name);
        var combined = new List<string>(rule.Inherits);
        var combinedTargets = new HashSet<string>(rule.Targets, StringComparer.OrdinalIgnoreCase);
        int combinedPriority = rule.Priority;
        var combinedTags = new HashSet<string>(rule.Tags, StringComparer.OrdinalIgnoreCase);
        var contentParts = new List<string>();

        foreach (var parentName in rule.Inherits)
        {
            if (!map.TryGetValue(parentName, out var parent))
                continue;

            if (visited.Contains(parentName))
                continue;

            var resolvedParent = ResolveSingle(parent, map, visited);
            foreach (var t in resolvedParent.Targets)
                combinedTargets.Add(t);
            foreach (var t in resolvedParent.Tags)
                combinedTags.Add(t);
            if (resolvedParent.Priority > combinedPriority)
                combinedPriority = resolvedParent.Priority;
            contentParts.Add(resolvedParent.Content);
        }

        contentParts.Add(rule.Content);
        visited.Remove(rule.Name);

        return new RuleRecord(
            rule.FilePath, rule.Name, rule.Description,
            combinedTargets.ToList(), combinedPriority,
            rule.Inherits, rule.Overrides, combinedTags.ToList(),
            string.Join("\n\n", contentParts));
    }

    private static List<string>? DetectCycle(string start, IReadOnlyList<RuleRecord> all,
        HashSet<string> visited)
    {
        var map = all.ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);
        var stack = new List<string> { start };
        var currentPath = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { start };

        if (Walk(start, map, stack, currentPath, visited))
            return stack;

        return null;
    }

    private static bool Walk(string current, Dictionary<string, RuleRecord> map,
        List<string> stack, HashSet<string> currentPath, HashSet<string> visited)
    {
        if (!map.TryGetValue(current, out var rule))
            return false;

        foreach (var parent in rule.Inherits)
        {
            if (!map.ContainsKey(parent))
                continue;

            if (currentPath.Contains(parent))
            {
                stack.Add(parent);
                return true;
            }

            if (visited.Contains(parent))
                continue;

            stack.Add(parent);
            currentPath.Add(parent);
            visited.Add(parent);

            if (Walk(parent, map, stack, currentPath, visited))
                return true;

            stack.RemoveAt(stack.Count - 1);
            currentPath.Remove(parent);
        }

        return false;
    }
}
