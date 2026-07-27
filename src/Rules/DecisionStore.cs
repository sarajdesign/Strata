using System.Text;
using Studio.Indexer;
using Studio.Logging;

namespace Studio.Rules;

public static class DecisionStore
{
    public static string DecisionsDirectory =>
        Path.Combine(ProjectWorkspace.RootDirectory, ".studio", "decisions");

    public static IReadOnlyList<DecisionRecord> LoadAll() =>
        WorkspaceIndex.Instance.GetDecisions();

    public static void Invalidate() =>
        WorkspaceIndex.Instance.Invalidate("decisions");

    public static DecisionRecord? FindById(string id) =>
        WorkspaceIndex.Instance.FindDecision(id);

    public static DecisionRecord? FindByQuestion(string question) =>
        WorkspaceIndex.Instance.FindDecisionByQuestion(question);

    public static DecisionRecord Save(string id, string question, string answer, List<string> options, string? context, string? project, string? target)
    {
        string dir = DecisionsDirectory;
        Directory.CreateDirectory(dir);

        string filePath = Path.Combine(dir, $"{id}.md");
        var record = new DecisionRecord(
            filePath, id, question, answer, options, context, project, target, DateTime.UtcNow);

        var sb = new StringBuilder();
        sb.AppendLine("---");
        sb.AppendLine($"id: {id}");
        sb.AppendLine($"question: {question}");
        sb.AppendLine($"answer: {answer}");
        sb.AppendLine($"options: [{string.Join(", ", options.Select(o => $"\"{o}\""))}]");
        if (!string.IsNullOrWhiteSpace(context))
            sb.AppendLine($"context: {context}");
        if (!string.IsNullOrWhiteSpace(project))
            sb.AppendLine($"project: {project}");
        if (!string.IsNullOrWhiteSpace(target))
            sb.AppendLine($"target: {target}");
        sb.AppendLine($"createdAt: {record.CreatedAt:O}");
        sb.AppendLine("---");

        File.WriteAllText(filePath, sb.ToString());

        Invalidate();
        Logger.Info(LogCategory.Decision, $"Decision saved: {id} → {answer} (project={project}, target={target})");
        return record;
    }

    private const int MaxPromptDecisions = 30;

    public static IReadOnlyList<DecisionRecord> Search(string query, string? target = null)
    {
        var results = WorkspaceIndex.Instance.SearchDecisions(query, target);
        Logger.Debug(LogCategory.Decision, $"Search('{query}'{(target is not null ? $", {target}" : "")}): {results.Count} results");
        return results;
    }

    public static string FormatForSystemPrompt()
    {
        var all = LoadAll();
        if (all.Count == 0)
            return "";

        var sb = new StringBuilder();
        sb.AppendLine();
        sb.AppendLine("## Previously Recorded Decisions");
        sb.AppendLine("Compact summary (most recent first). If nothing matches below,");
        sb.AppendLine("call search_decisions to find relevant past decisions.");
        sb.AppendLine();

        var entries = all.OrderByDescending(d => d.CreatedAt).Take(MaxPromptDecisions).ToList();

        foreach (var d in entries)
        {
            string targetTag = !string.IsNullOrWhiteSpace(d.Target) ? $" [{d.Target}]" : "";
            sb.AppendLine($"  [{d.Id}]{targetTag} {d.Question} → {d.Answer}");
        }

        int total = all.Count;
        if (total > MaxPromptDecisions)
        {
            sb.AppendLine();
            sb.AppendLine($"  ... and {total - MaxPromptDecisions} more. Use search_decisions to find them.");
        }

        return sb.ToString();
    }

    internal static DecisionRecord? ParseDecisionFile(string filePath)
    {
        string text = File.ReadAllText(filePath);

        if (!text.StartsWith("---"))
            return null;

        int endIndex = text.IndexOf("---", 3, StringComparison.Ordinal);
        if (endIndex < 0)
            return null;

        string frontmatter = text[3..endIndex].Trim();

        string id = "";
        string question = "";
        string answer = "";
        var options = new List<string>();
        string? context = null;
        string? project = null;
        string? target = null;
        DateTime createdAt = DateTime.MinValue;

        foreach (string line in frontmatter.Split('\n'))
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("id:", StringComparison.OrdinalIgnoreCase))
                id = trimmed["id:".Length..].Trim().Trim('"');
            else if (trimmed.StartsWith("question:", StringComparison.OrdinalIgnoreCase))
                question = trimmed["question:".Length..].Trim().Trim('"');
            else if (trimmed.StartsWith("answer:", StringComparison.OrdinalIgnoreCase))
                answer = trimmed["answer:".Length..].Trim().Trim('"');
            else if (trimmed.StartsWith("options:", StringComparison.OrdinalIgnoreCase))
                options = ParseOptions(trimmed["options:".Length..]);
            else if (trimmed.StartsWith("context:", StringComparison.OrdinalIgnoreCase))
                context = trimmed["context:".Length..].Trim().Trim('"');
            else if (trimmed.StartsWith("project:", StringComparison.OrdinalIgnoreCase))
                project = trimmed["project:".Length..].Trim().Trim('"');
            else if (trimmed.StartsWith("target:", StringComparison.OrdinalIgnoreCase))
                target = trimmed["target:".Length..].Trim().Trim('"');
            else if (trimmed.StartsWith("createdAt:", StringComparison.OrdinalIgnoreCase))
                DateTime.TryParse(trimmed["createdAt:".Length..].Trim(), out createdAt);
        }

        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(question) || string.IsNullOrWhiteSpace(answer))
            return null;

        return new DecisionRecord(filePath, id, question, answer, options, context, project, target, createdAt);
    }

    private static List<string> ParseOptions(string value)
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
