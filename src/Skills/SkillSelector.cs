namespace Studio.Skills;

public static class SkillSelector
{
    public static IReadOnlyList<SkillInfo> SelectForPrompt(string prompt, string? target)
    {
        var all = SkillLoader.LoadAll();
        if (all.Count == 0)
            return [];

        // First, filter by project target if available
        var candidates = all.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(target))
        {
            var targetMatch = all.Where(s =>
                s.Targets.Count == 0 ||
                s.Targets.Any(t => t.Equals(target, StringComparison.OrdinalIgnoreCase))).ToList();

            if (targetMatch.Count > 0)
                candidates = targetMatch;
        }

        var promptWords = prompt.ToLowerInvariant()
            .Split([' ', ',', '.', '!', '?', ':', ';', '\n', '\r', '\t', '(', ')', '[', ']', '{', '}'],
                   StringSplitOptions.RemoveEmptyEntries)
            .Distinct()
            .ToHashSet();

        var scored = candidates
            .Select(s => new
            {
                Skill = s,
                Score = s.Tags.Count(t => promptWords.Contains(t.ToLowerInvariant())) +
                        (s.Name.Split('-', '_', ' ').Any(n => promptWords.Contains(n.ToLowerInvariant())) ? 2 : 0)
            })
            .OrderByDescending(x => x.Score)
            .ToList();

        // If no keywords matched, fall back to all target-matched skills
        if (scored.All(x => x.Score == 0))
            return candidates.ToList();

        // Return only skills with a positive score, up to 10
        return scored.Where(x => x.Score > 0).Take(10).Select(x => x.Skill).ToList();
    }

    public static string BuildSystemPrompt(string userPrompt, string? target, IReadOnlyList<SkillInfo> skills)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("You are StudioCLI, a design-to-code compiler. ");
        sb.Append("Translate designs into production-ready output based on the project target and relevant skills.");

        if (!string.IsNullOrWhiteSpace(target))
        {
            sb.AppendLine();
            sb.Append($"Current project target: {target}");
        }

        if (skills.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine();
            sb.AppendLine("Relevant skills:");
            sb.AppendLine(new string('-', 40));

            foreach (var skill in skills)
            {
                sb.AppendLine($"--- {skill.Name} ---");
                if (!string.IsNullOrWhiteSpace(skill.Description))
                    sb.AppendLine(skill.Description);
                sb.AppendLine();
                sb.AppendLine(skill.Content);
                sb.AppendLine(new string('-', 40));
            }
        }

        return sb.ToString();
    }
}
