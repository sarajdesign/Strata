using System.Text.Json;
using Studio.Logging;

namespace Studio.Figma;

public static class FigmaBridge
{
    private static FigmaEngine? _engine;

    private static void EnsureRunning()
    {
        if (_engine?.IsRunning != true)
        {
            _engine?.Stop();
            _engine?.Dispose();
            _engine = new FigmaEngine();
            _engine.Start();
            Logger.Info(LogCategory.System, "Figma relay started");
        }
    }

    public static bool IsRunning => _engine?.IsRunning == true;

    public static int Port => _engine?.Relay.Port ?? FigmaProtocol.DefaultPort;

    public static string? GetActiveSessionId()
    {
        EnsureRunning();
        return _engine?.Sessions.GetActiveSessionId();
    }

    public static IReadOnlyList<FigmaSession> GetSessions()
    {
        EnsureRunning();
        return _engine?.Sessions.GetActiveSessions() ?? [];
    }

    public static string GetStatusReport()
    {
        if (!IsRunning)
            return "Figma relay: STOPPED. Run `figma start` to start the relay on port 3055.";

        var sessions = GetSessions();
        if (sessions.Count == 0)
            return $"Figma relay: RUNNING on port {Port}. No plugin sessions connected.\n" +
                   "To connect:\n" +
                   "  1. Open Figma desktop\n" +
                   "  2. Plugins → Development → Import plugin from manifest → select figma-plugin/manifest.json\n" +
                   "  3. Open the StudioCLI plugin (Plugins → Development → StudioCLI)\n" +
                   "  4. The plugin will auto-connect to ws://127.0.0.1:3055";

        var s = sessions[0];
        return $"Figma relay: RUNNING on port {Port}\n" +
               $"Plugin: CONNECTED (session {s.SessionId[..8]}...)\n" +
               $"File: {s.FileName ?? "unknown"}\n" +
               $"Page: {s.PageName ?? "unknown"}\n" +
               $"Last activity: {s.LastActivityAt:HH:mm:ss} UTC";
    }

    public static string? SendToolRequest(string method, string? argsJson, int timeoutSeconds = 10)
    {
        EnsureRunning();

        // Retry a few times with small delay to allow plugin handshake
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var sessionId = GetActiveSessionId();
            if (sessionId is not null)
                return SendToPlugin(method, argsJson, sessionId, timeoutSeconds);

            if (attempt < 2)
                Thread.Sleep(500);
        }

        return GetStatusReport();
    }

    private static string? SendToPlugin(string method, string? argsJson, string sessionId, int timeoutSeconds)
    {
        object? paramsObj = null;
        if (!string.IsNullOrWhiteSpace(argsJson))
        {
            try
            {
                paramsObj = JsonSerializer.Deserialize<JsonElement>(argsJson);
            }
            catch (JsonException ex)
            {
                Logger.Warning(LogCategory.System, $"Figma invalid JSON: {ex.Message}");
                return $"Invalid JSON arguments: {ex.Message}";
            }
        }

        try
        {
            var request = Envelope.CreateRequest(method, paramsObj, sessionId);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var response = _engine!.Tools.SendToPluginAndWait(_engine.Relay, request, TimeSpan.FromSeconds(timeoutSeconds))
                .GetAwaiter().GetResult();
            sw.Stop();

            if (response.Kind == MessageKind.Error)
            {
                Logger.Warning(LogCategory.System, $"Figma tool '{method}' error: {response.Error?.Code} {response.Error?.Message}");
                if (response.Error?.Code == "METHOD_NOT_FOUND")
                    return $"Plugin has no '{method}' handler. Available tools are handled server-side; try using a different tool name.";

                return $"Plugin error ({response.Error?.Code}): {response.Error?.Message}";
            }

            if (response.Result is null)
                return "Tool returned empty result.";

            string raw = response.Result.Value.GetRawText();
            if (string.IsNullOrWhiteSpace(raw))
                return "Tool returned empty result.";

            Logger.Debug(LogCategory.System, $"Figma '{method}' completed ({sw.ElapsedMilliseconds}ms)");
            return raw;
        }
        catch (TimeoutException)
        {
            Logger.Warning(LogCategory.System, $"Figma '{method}' timed out ({timeoutSeconds}s)");
            return $"Request '{method}' timed out after {timeoutSeconds}s. Make sure the Figma plugin is open and connected.";
        }
        catch (Exception ex)
        {
            Logger.Error(LogCategory.System, $"Figma '{method}' failed: {ex.Message}");
            return $"Request '{method}' failed: {ex.Message}";
        }
    }

    public static void Stop()
    {
        if (_engine is not null)
        {
            _engine.Stop();
            _engine.Dispose();
            _engine = null;
            Logger.Info(LogCategory.System, "Figma relay stopped");
        }
    }
}
