namespace Studio.Skills;

public sealed record SkillObservation(
    int Number,
    string Title,
    string Status,
    string Date,
    string SessionContext,
    string SkillName,
    string Issue,
    string SuggestedImprovement,
    string Principle);

public static class SkillObserver
{
    private static readonly string ObsDir =
        Path.Combine(ProjectWorkspace.RootDirectory, ".studio", "observations");
    private static readonly string LogPath =
        Path.Combine(ObsDir, "log.md");
    private static readonly string LastReviewPath =
        Path.Combine(ObsDir, "last-review-date.txt");
    private static readonly object Lock = new();

    public static void EnsureInitialized()
    {
        lock (Lock)
        {
            if (!Directory.Exists(ObsDir))
                Directory.CreateDirectory(ObsDir);

            if (!File.Exists(LogPath))
            {
                File.WriteAllText(LogPath, """"
# Skill Observation Log

Observations captured during task-oriented work.

**Status key:** OPEN = not yet actioned | ACTIONED (YYYY-MM-DD) = skill updated/created | DECLINED (YYYY-MM-DD) = user decided not to pursue

---

"""");
            }

            if (!File.Exists(LastReviewPath))
                File.WriteAllText(LastReviewPath, "never");
        }
    }

    public static int GetNextNumber()
    {
        lock (Lock)
        {
            if (!File.Exists(LogPath)) return 1;

            var lines = File.ReadAllLines(LogPath);
            int max = 0;
            foreach (var line in lines)
            {
                if (line.StartsWith("### Observation ") && line.Contains(':'))
                {
                    int colon = line.IndexOf(':');
                    string numPart = line["### Observation ".Length..colon].Trim();
                    if (int.TryParse(numPart, out int n) && n > max)
                        max = n;
                }
            }
            return max + 1;
        }
    }

    public static void Log(SkillObservation observation)
    {
        EnsureInitialized();
        lock (Lock)
        {
            int number = observation.Number > 0 ? observation.Number : GetNextNumber();
            string entry = $"""
### Observation {number}: {observation.Title}

**Status:** {observation.Status}
**Date:** {observation.Date}
**Session context:** {observation.SessionContext}
**Skill:** {observation.SkillName}

**Issue:** {observation.Issue}

**Suggested improvement:** {observation.SuggestedImprovement}

**Principle:** {observation.Principle}

---
""";
            File.AppendAllText(LogPath, entry);
        }
    }

    public static List<SkillObservation> GetOpenObservations()
    {
        EnsureInitialized();
        lock (Lock)
        {
            var result = new List<SkillObservation>();
            var text = File.ReadAllText(LogPath);
            var entries = text.Split("### Observation ", StringSplitOptions.RemoveEmptyEntries);

            foreach (var entry in entries)
            {
                if (entry.Contains("**Status:** OPEN") && entry.Contains(':'))
                {
                    int colon = entry.IndexOf(':');
                    if (int.TryParse(entry[..colon].Trim(), out int num))
                    {
                        string title = entry[(colon + 1)..].Trim().Split('\n')[0].Trim();
                        result.Add(new SkillObservation(num, title, "OPEN", "", "", "", "", "", ""));
                    }
                }
            }
            return result;
        }
    }

    public static bool NeedsReview()
    {
        EnsureInitialized();
        lock (Lock)
        {
            if (!File.Exists(LastReviewPath)) return true;
            string content = File.ReadAllText(LastReviewPath).Trim();
            if (content == "never") return true;

            if (DateTime.TryParse(content, out var lastReview))
                return (DateTime.UtcNow - lastReview).TotalDays > 7;

            return true;
        }
    }

    public static void MarkReviewed()
    {
        lock (Lock)
        {
            File.WriteAllText(LastReviewPath, DateTime.UtcNow.ToString("yyyy-MM-dd"));
        }
    }
}
