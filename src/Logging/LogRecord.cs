using System.Text.Json;

namespace Studio.Logging;

public enum LogLevel
{
    Debug,
    Info,
    Warning,
    Error
}

public enum LogCategory
{
    System,
    Session,
    Prompt,
    Model,
    Tool,
    Rule,
    Skill,
    Decision
}

public record LogRecord(
    DateTime Timestamp,
    LogLevel Level,
    LogCategory Category,
    string Message,
    string? Data = null)
{
    public string ToJsonLine()
    {
        return JsonSerializer.Serialize(new
        {
            t = Timestamp.ToString("O"),
            l = Level.ToString(),
            c = Category.ToString(),
            m = Message,
            d = Data
        });
    }

    public string ToDisplayString()
    {
        string ts = Timestamp.ToString("HH:mm:ss");
        string level = Level switch
        {
            LogLevel.Debug => "dbg",
            LogLevel.Info => "inf",
            LogLevel.Warning => "wrn",
            LogLevel.Error => "err",
            _ => "?"
        };
        return $"{ts} [{level}] [{Category}] {Message}";
    }
}
