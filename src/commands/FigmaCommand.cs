using System.Text.Json;

namespace Studio.Commands;

public sealed class FigmaCommand : Studio.ICommand
{
    public string Name => "figma";

    private static Figma.FigmaEngine? _engine;

    public bool Execute(string[] args)
    {
        if (args.Length == 0)
        {
            PrintStatus();
            return true;
        }

        switch (args[0].ToLowerInvariant())
        {
            case "start":
                return StartRelay();

            case "stop":
                return StopRelay();

            case "restart":
                return RestartRelay();

            case "ping":
                return PingPlugin();

            case "call":
                return CallTool(args.Skip(1).ToArray());

            default:
                Console.WriteLine($"Unknown figma subcommand '{args[0]}'.");
                Console.WriteLine("Usage: figma [start|stop|restart|ping|call]");
                return true;
        }
    }

    private bool StartRelay()
    {
        if (_engine?.IsRunning == true)
        {
            Console.WriteLine("Figma relay is already running.");
            return true;
        }
        _engine = new Figma.FigmaEngine();
        _engine.Start();
        Console.WriteLine($"Figma relay started on port {Figma.FigmaProtocol.DefaultPort}.");
        return true;
    }

    private bool StopRelay()
    {
        if (_engine?.IsRunning != true)
        {
            Console.WriteLine("Figma relay is not running.");
            return true;
        }
        _engine.Stop();
        _engine.Dispose();
        _engine = null;
        Console.WriteLine("Figma relay stopped.");
        return true;
    }

    private bool RestartRelay()
    {
        if (_engine?.IsRunning == true)
        {
            _engine.Stop();
            _engine.Dispose();
        }
        _engine = new Figma.FigmaEngine();
        _engine.Start();
        Console.WriteLine($"Figma relay restarted on port {Figma.FigmaProtocol.DefaultPort}.");
        return true;
    }

    private bool PingPlugin()
    {
        if (!EnsureRunning()) return true;

        var sessionId = _engine!.Sessions.GetActiveSessionId();
        if (sessionId is null)
        {
            Console.WriteLine("No connected Figma plugin session.");
            return true;
        }

        try
        {
            var request = Figma.Envelope.CreateRequest("ping", null, sessionId);
            var response = _engine.Tools.SendToPluginAndWait(_engine.Relay, request, TimeSpan.FromSeconds(10))
                .GetAwaiter().GetResult();

            if (response.Kind == Figma.MessageKind.Error)
            {
                Console.WriteLine($"Plugin error: {response.Error?.Code} - {response.Error?.Message}");
            }
            else
            {
                var result = response.ResultAs<Figma.PingResult>();
                Console.WriteLine("Plugin ping succeeded:");
                Console.WriteLine($"  Version : {result?.ServerVersion ?? "?"}");
                Console.WriteLine($"  Status  : {result?.Status ?? "?"}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Plugin ping failed: {ex.Message}");
        }

        return true;
    }

    private bool CallTool(string[] args)
    {
        if (!EnsureRunning()) return true;
        if (args.Length == 0)
        {
            Console.WriteLine("Usage: figma call <tool> [jsonArgs] [--local]");
            Console.WriteLine("Tools: ping, get_selection, get_document, get_metadata, get_styles,");
            Console.WriteLine("       get_variable_defs, get_local_components, get_design_context");
            Console.WriteLine("Flags: --local  Force local handler (skip plugin)");
            Console.WriteLine("Example: figma call get_metadata");
            Console.WriteLine("Example: figma call get_design_context {\"detail\":\"compact\"}");
            Console.WriteLine("Example: figma call get_selection --local");
            return true;
        }

        bool forceLocal = args.Contains("--local");
        string toolName = args[0];

        string? jsonArgs = args.Length > 1
            ? string.Join(" ", args.Skip(1).TakeWhile(a => a != "--local"))
            : null;

        object? paramsObj = null;
        if (!string.IsNullOrWhiteSpace(jsonArgs))
        {
            try
            {
                paramsObj = JsonSerializer.Deserialize<JsonElement>(jsonArgs);
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"Invalid JSON arguments: {ex.Message}");
                return true;
            }
        }

        // Try plugin first unless --local
        bool handled = false;
        if (!forceLocal)
        {
            var sessionId = _engine!.Sessions.GetActiveSessionId();
            if (sessionId is not null)
            {
                try
                {
                    Console.WriteLine($"Calling '{toolName}' on Figma plugin...");
                    var request = Figma.Envelope.CreateRequest(toolName, paramsObj, sessionId);
                    var response = _engine.Tools.SendToPluginAndWait(_engine.Relay, request, TimeSpan.FromSeconds(5))
                        .GetAwaiter().GetResult();

                    if (response.Kind == Figma.MessageKind.Error)
                    {
                        if (response.Error?.Code == "METHOD_NOT_FOUND")
                        {
                            Console.WriteLine($"Plugin has no '{toolName}' handler, falling back to local...");
                        }
                        else
                        {
                            Console.WriteLine($"Tool error: {response.Error?.Code} - {response.Error?.Message}");
                            handled = true;
                        }
                    }
                    else if (response.Result is not null)
                    {
                        string prettyJson = JsonSerializer.Serialize(
                            JsonSerializer.Deserialize<JsonElement>(response.Result.Value.GetRawText()),
                            new JsonSerializerOptions { WriteIndented = true });
                        Console.WriteLine(prettyJson);
                        handled = true;
                    }
                    else
                    {
                        Console.WriteLine("Tool returned empty result.");
                        handled = true;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Plugin call failed ({ex.Message}). Use --local to run locally.");
                    handled = true;
                }
            }
        }

        if (handled) return true;

        // Use local server-side handler
        var handler = _engine!.Tools.GetHandler(toolName);
        if (handler is null)
        {
            Console.WriteLine($"Unknown tool '{toolName}'. Available: ping, get_selection, get_document, get_metadata, get_styles, get_variable_defs, get_local_components, get_design_context");
            return true;
        }

        try
        {
            var result = handler.Execute(
                paramsObj is JsonElement je ? je : null,
                "local")
                .GetAwaiter().GetResult();

            if (result.IsError)
            {
                Console.WriteLine($"Tool error: {result.ErrorCode} - {result.ErrorMessage}");
            }
            else if (result.Data is not null)
            {
                string prettyJson = JsonSerializer.Serialize(result.Data,
                    new JsonSerializerOptions { WriteIndented = true });
                Console.WriteLine(prettyJson);
            }
            else
            {
                Console.WriteLine("Tool returned empty result.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Tool failed: {ex.Message}");
        }

        return true;
    }

    private void PrintStatus()
    {
        Console.WriteLine("Figma Integration");
        Console.WriteLine("-----------------");
        Console.WriteLine($"Status : {(_engine?.IsRunning == true ? "Running" : "Stopped")}");
        if (_engine?.IsRunning == true)
        {
            var sessions = _engine.Sessions.GetActiveSessions();
            Console.WriteLine($"Port   : {_engine.Relay.Port}");
            Console.WriteLine($"Sessions : {sessions.Count}");
            foreach (var session in sessions)
            {
                Console.WriteLine($"  {session.SessionId[..8]}... | Connected: {session.IsConnected} | File: {session.FileName ?? "-"} | Page: {session.PageName ?? "-"}");
            }
        }
    }

    private bool EnsureRunning()
    {
        if (_engine?.IsRunning != true)
        {
            Console.WriteLine("Figma relay is not running. Start with: figma start");
            return false;
        }
        return true;
    }
}
