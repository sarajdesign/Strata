using System.Text.Json.Serialization;

namespace Studio.Sessions;

public sealed class SessionRecord
{
    private static readonly string[] Adjectives = [
        "amber", "bold", "crisp", "deep", "eager", "fast", "grand", "happy",
        "ivory", "jade", "keen", "lunar", "mellow", "noble", "open", "proud",
        "quiet", "rapid", "sharp", "tender", "ultra", "vivid", "warm", "young",
        "brave", "calm", "dark", "eldritch", "frosty", "gentle", "hushed"
    ];

    private static readonly string[] Nouns = [
        "arc", "bloom", "cloud", "dawn", "echo", "flame", "glade", "haven",
        "isle", "jewel", "knot", "lodge", "meadow", "night", "oasis", "peak",
        "quest", "raven", "stone", "torch", "urban", "vale", "wave", "yield",
        "basin", "cove", "delta", "fjord", "geode", "holly", "iris", "jade"
    ];

    public static string GenerateName(string id)
    {
        int hash = HashId(id);
        int adjIdx = Math.Abs(hash) % Adjectives.Length;
        int nounIdx = (Math.Abs(hash) / Adjectives.Length) % Nouns.Length;
        return $"{Adjectives[adjIdx]}-{Nouns[nounIdx]}";
    }

    private static int HashId(string id)
    {
        unchecked
        {
            int h = 17;
            foreach (char c in id)
                h = h * 31 + c;
            return h;
        }
    }

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Label { get; set; } = "";
    public string Target { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int MessageCount { get; set; }
    public bool SystemInitialized { get; set; }
    public string SystemPrompt { get; set; } = "";
    public List<SessionMessage> Messages { get; set; } = [];
}

public sealed class SessionMessage
{
    public string Role { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}
