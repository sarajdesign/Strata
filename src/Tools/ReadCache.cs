using System.Collections.Concurrent;

namespace Studio.Tools;

public static class ReadCache
{
    private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static void Clear() => Cache.Clear();

    public static string? Get(string key)
    {
        Cache.TryGetValue(key, out string? value);
        return value;
    }

    public static void Set(string key, string value) => Cache[key] = value;
}
