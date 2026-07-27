using System.Text.Json;

namespace Studio.Sessions;

public static class SessionStore
{
    private static string StoreDir =>
        Path.Combine(Environment.CurrentDirectory, ".studio", "sessions");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static void EnsureDir() => Directory.CreateDirectory(StoreDir);

    public static string Save(SessionRecord session)
    {
        EnsureDir();
        session.UpdatedAt = DateTime.UtcNow;
        session.MessageCount = session.Messages.Count;
        string path = Path.Combine(StoreDir, $"{session.Id}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(session, JsonOptions));
        return session.Id;
    }

    public static SessionRecord? Load(string id)
    {
        string path = Path.Combine(StoreDir, $"{id}.json");
        if (!File.Exists(path)) return null;
        return JsonSerializer.Deserialize<SessionRecord>(File.ReadAllText(path), JsonOptions);
    }

    public static List<SessionRecord> List()
    {
        EnsureDir();
        return Directory.GetFiles(StoreDir, "*.json")
            .AsParallel()
            .Select(file =>
            {
                try { return JsonSerializer.Deserialize<SessionRecord>(File.ReadAllText(file), JsonOptions); }
                catch { return null; }
            })
            .Where(s => s is not null)
            .Cast<SessionRecord>()
            .OrderByDescending(s => s.UpdatedAt)
            .ToList();
    }

    public static bool Delete(string id)
    {
        string path = Path.Combine(StoreDir, $"{id}.json");
        if (!File.Exists(path)) return false;
        File.Delete(path);
        return true;
    }

    public static string? GetLatestId()
    {
        EnsureDir();
        return Directory.GetFiles(StoreDir, "*.json")
            .AsParallel()
            .Select(f => JsonSerializer.Deserialize<SessionRecord>(File.ReadAllText(f), JsonOptions))
            .Where(s => s is not null)
            .OrderByDescending(s => s!.UpdatedAt)
            .Select(s => s!.Id)
            .FirstOrDefault();
    }
}
