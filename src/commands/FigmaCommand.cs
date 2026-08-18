using System.Text.Json;

namespace Studio.Commands;

public sealed class FigmaCommand : Studio.ICommand
{
    public string Name => "figma";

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

            case "status":
                PrintStatus();
                return true;

            case "ping":
                return PingPlugin();

            case "call":
                return CallTool(args.Skip(1).ToArray());

            default:
                Console.WriteLine($"Unknown figma subcommand '{args[0]}'.");
                Console.WriteLine("Usage: figma [start|stop|restart|ping|status|call]");
                return true;
        }
    }

    private bool StartRelay()
    {
        if (Figma.FigmaBridge.IsRunning)
        {
            Console.WriteLine("Figma relay is already running.");
            return true;
        }
        _ = Figma.FigmaBridge.GetActiveSessionId();
        Console.WriteLine($"Figma relay started on port {Figma.FigmaProtocol.DefaultPort}.");
        return true;
    }

    private bool StopRelay()
    {
        if (!Figma.FigmaBridge.IsRunning)
        {
            Console.WriteLine("Figma relay is not running.");
            return true;
        }
        Figma.FigmaBridge.Stop();
        Console.WriteLine("Figma relay stopped.");
        return true;
    }

    private bool RestartRelay()
    {
        Figma.FigmaBridge.Stop();
        _ = Figma.FigmaBridge.GetActiveSessionId();
        Console.WriteLine($"Figma relay restarted on port {Figma.FigmaProtocol.DefaultPort}.");
        return true;
    }

    private bool PingPlugin()
    {
        var result = Figma.FigmaBridge.SendToolRequest("ping", null);
        if (result is null || result.StartsWith("No Figma plugin"))
        {
            Console.WriteLine(result ?? "No connected Figma plugin session.");
            return true;
        }

        try
        {
            using var doc = JsonDocument.Parse(result);
            var root = doc.RootElement;
            Console.WriteLine("Plugin ping succeeded:");
            Console.WriteLine($"  Version : {(root.TryGetProperty("serverVersion", out var sv) ? sv.GetString() : "?")}");
            Console.WriteLine($"  Status  : {(root.TryGetProperty("status", out var st) ? st.GetString() : "?")}");
        }
        catch
        {
            Console.WriteLine($"Plugin response: {result}");
        }

        return true;
    }

    private bool CallTool(string[] args)
    {
        if (args.Length == 0)
        {
            Console.WriteLine("Usage: figma call <tool> [jsonArgs]");
            Console.WriteLine("Tools: ping, get_selection, get_document, get_metadata, get_styles,");
            Console.WriteLine("       get_variable_defs, get_local_components, get_design_context,");
            Console.WriteLine("       render_image, get_node");
            Console.WriteLine("Example: figma call get_metadata");
            Console.WriteLine("Example: figma call get_design_context {\"detail\":\"compact\"}");
            Console.WriteLine("Example: figma call render_image {\"nodeId\":\"1:2\",\"format\":\"png\",\"scale\":1}");
            Console.WriteLine("Example: figma call get_selection");
            return true;
        }

        string toolName = args[0];

        string? jsonArgs = args.Length > 1
            ? string.Join(" ", args.Skip(1))
            : null;

        var sessions = Figma.FigmaBridge.GetSessions();
        if (sessions.Count == 0)
        {
            Console.WriteLine("No connected Figma plugin session. Start the Figma plugin first.");
            return true;
        }

        Console.WriteLine($"Calling '{toolName}' on Figma plugin...");
        int toolTimeout = toolName == "render_image" ? 30 : 10;
        var result = Figma.FigmaBridge.SendToolRequest(toolName, jsonArgs, toolTimeout);

        if (result is null)
        {
            Console.WriteLine("No response from Figma plugin.");
            return true;
        }

        try
        {
            string prettyJson = JsonSerializer.Serialize(
                JsonSerializer.Deserialize<JsonElement>(result),
                new JsonSerializerOptions { WriteIndented = true });
            Console.WriteLine(prettyJson);
        }
        catch
        {
            Console.WriteLine(result);
        }

        return true;
    }

    private void PrintStatus()
    {
        Console.WriteLine(Figma.FigmaBridge.GetStatusReport());
    }
}
