using System.Text.Json;
using Studio;

namespace Studio.Logging;

public static class LogStore
{
    private static string StoreDir =>
        Path.Combine(ProjectWorkspace.RootDirectory, ".studio", "logs");

    public static void EnsureDir() => Directory.CreateDirectory(StoreDir);

    public static void Write(LogRecord entry)
    {
        EnsureDir();
        string filePath = Path.Combine(StoreDir, $"{entry.Timestamp:yyyy-MM-dd}.jsonl");
        lock (WriteLock)
        {
            File.AppendAllText(filePath, entry.ToJsonLine() + "\n");
        }
    }

    private static readonly object WriteLock = new();

    public static List<LogRecord> Search(
        LogLevel? minLevel = null,
        LogCategory? category = null,
        string? textFilter = null,
        int maxResults = 100,
        int maxDays = 7)
    {
        var results = new List<LogRecord>();
        var dir = StoreDir;
        if (!Directory.Exists(dir)) return results;

        var today = DateTime.UtcNow.Date;

        for (int i = 0; i < maxDays; i++)
        {
            string date = today.AddDays(-i).ToString("yyyy-MM-dd");
            string filePath = Path.Combine(dir, $"{date}.jsonl");
            if (!File.Exists(filePath)) continue;

            foreach (string line in File.ReadLines(filePath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    var entry = ParseLine(line);
                    if (entry is null) continue;

                    if (minLevel.HasValue && entry.Level < minLevel.Value) continue;
                    if (category.HasValue && entry.Category != category.Value) continue;
                    if (textFilter is not null &&
                        !entry.Message.Contains(textFilter, StringComparison.OrdinalIgnoreCase))
                        continue;

                    results.Add(entry);
                    if (results.Count >= maxResults) return results;
                }
                catch { }
            }

            if (results.Count >= maxResults) break;
        }

        return results;
    }

    public static List<LogRecord> GetRecent(int count = 50)
    {
        return Search(maxResults: count);
    }

    private static LogRecord? ParseLine(string jsonLine)
    {
        using var doc = JsonDocument.Parse(jsonLine);
        var root = doc.RootElement;

        DateTime ts = root.TryGetProperty("t", out var tEl)
            ? DateTime.Parse(tEl.GetString()!)
            : DateTime.MinValue;
        LogLevel level = Enum.TryParse<LogLevel>(
            root.GetProperty("l").GetString(), true, out var l) ? l : LogLevel.Info;
        LogCategory cat = Enum.TryParse<LogCategory>(
            root.GetProperty("c").GetString(), true, out var c) ? c : LogCategory.System;
        string msg = root.GetProperty("m").GetString() ?? "";
        string? data = root.TryGetProperty("d", out var dEl) ? dEl.GetString() : null;

        return new LogRecord(ts, level, cat, msg, data);
    }
}
