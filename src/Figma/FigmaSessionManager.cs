using System.Collections.Concurrent;

namespace Studio.Figma;

public class FigmaSession
{
    public string SessionId { get; set; } = Envelope.NewId();
    public string? ClientVersion { get; set; }
    public DateTime ConnectedAt { get; } = DateTime.UtcNow;
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
    public string? FileName { get; set; }
    public string? PageId { get; set; }
    public string? PageName { get; set; }
    public bool IsConnected { get; set; } = true;
}

public class FigmaSessionManager
{
    private readonly ConcurrentDictionary<string, FigmaSession> _sessions = new();
    private readonly TimeSpan _disconnectGrace = TimeSpan.FromSeconds(30);
    private readonly TimeSpan _heartbeatInterval = TimeSpan.FromSeconds(15);
    private readonly int _maxMissedHeartbeats = 2;

    public FigmaSession CreateSession(string? clientVersion = null)
        => CreateSession(Envelope.NewId(), clientVersion);

    public FigmaSession CreateSession(string sessionId, string? clientVersion = null)
    {
        if (_sessions.TryGetValue(sessionId, out var existing))
        {
            existing.IsConnected = true;
            existing.LastActivityAt = DateTime.UtcNow;
            return existing;
        }

        var session = new FigmaSession
        {
            SessionId = sessionId,
            ClientVersion = clientVersion,
            IsConnected = true
        };
        _sessions[sessionId] = session;
        return session;
    }

    public FigmaSession? GetSession(string sessionId)
    {
        return _sessions.TryGetValue(sessionId, out var session) ? session : null;
    }

    public void DisconnectSession(string sessionId)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.IsConnected = false;
            session.LastActivityAt = DateTime.UtcNow;
        }
    }

    public void RemoveSession(string sessionId)
    {
        _sessions.TryRemove(sessionId, out _);
    }

    public void RecordActivity(string sessionId, string? fileName, string? pageId, string? pageName)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            session.LastActivityAt = DateTime.UtcNow;
            if (fileName is not null) session.FileName = fileName;
            if (pageId is not null) session.PageId = pageId;
            if (pageName is not null) session.PageName = pageName;
        }
    }

    public IReadOnlyList<FigmaSession> GetActiveSessions()
    {
        var cutoff = DateTime.UtcNow - _disconnectGrace;
        return _sessions.Values
            .Where(s => s.IsConnected || s.LastActivityAt > cutoff)
            .ToList();
    }

    public string? GetActiveSessionId()
    {
        return _sessions.Values
            .Where(s => s.IsConnected)
            .OrderByDescending(s => s.LastActivityAt)
            .FirstOrDefault()?
            .SessionId;
    }

    public void CleanupStaleSessions()
    {
        var cutoff = DateTime.UtcNow - _disconnectGrace;
        foreach (var kvp in _sessions)
        {
            if (!kvp.Value.IsConnected && kvp.Value.LastActivityAt <= cutoff)
            {
                _sessions.TryRemove(kvp.Key, out _);
            }
        }
    }

    public TimeSpan HeartbeatInterval => _heartbeatInterval;
    public int MaxMissedHeartbeats => _maxMissedHeartbeats;
}
