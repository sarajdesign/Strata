namespace Studio.Logging;

public static class Logger
{
    public static void Log(LogLevel level, LogCategory category, string message, string? data = null)
    {
        var entry = new LogRecord(DateTime.UtcNow, level, category, message, data);
        LogStore.Write(entry);
    }

    public static void Debug(LogCategory category, string message, string? data = null)
        => Log(LogLevel.Debug, category, message, data);

    public static void Info(LogCategory category, string message, string? data = null)
        => Log(LogLevel.Info, category, message, data);

    public static void Warning(LogCategory category, string message, string? data = null)
        => Log(LogLevel.Warning, category, message, data);

    public static void Error(LogCategory category, string message, string? data = null)
        => Log(LogLevel.Error, category, message, data);
}
