using System.Text.Json;
using Studio.Providers;

namespace Studio.Commands;

public sealed class ViewCommand : Studio.ICommand
{
    public string Name => "view";

    public bool Execute(string[] args)
    {
        ProjectInfo? project;

        if (args.Length == 0)
        {
            if (!ProjectWorkspace.PromptForProject())
            {
                return true;
            }

            ProjectWorkspace.TryGetProject(ProjectWorkspace.SelectedProjectName!, out project);
        }
        else if (!ProjectWorkspace.TryGetProject(string.Join(' ', args), out project))
        {
            Console.WriteLine($"Project '{string.Join(' ', args)}' not found.");
            Console.WriteLine("Use \"select\" to choose an available project.");
            return true;
        }

        if (project is null) return true;

        Console.WriteLine("Studio Project");
        Console.WriteLine("--------------");
        Console.WriteLine($"Name      : {project.Name}");
        Console.WriteLine($"Target    : {project.Target}");
        Console.WriteLine($"Directory : {project.DirectoryPath}");
        Console.WriteLine($"Config    : {Path.Combine(".studio", "studio.json")}");

        // Read provider info
        string rootWorkspace = Path.Combine(ProjectWorkspace.RootDirectory, ".studio", "workspace.json");
        string projectWorkspace = Path.Combine(project.DirectoryPath, ".studio", "workspace.json");

        string? globalProvider = null;
        string? globalModel = null;
        string? globalAlias = null;
        double? globalTemp = null;
        int? globalLimit = null;

        if (File.Exists(rootWorkspace))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(rootWorkspace));
                globalProvider = doc.RootElement.TryGetProperty("provider", out JsonElement p) ? p.GetString() : null;
                globalModel = doc.RootElement.TryGetProperty("providerModel", out JsonElement m) ? m.GetString() : null;
                globalAlias = doc.RootElement.TryGetProperty("modelAlias", out JsonElement a) ? a.GetString() : null;
                globalTemp = doc.RootElement.TryGetProperty("temperature", out JsonElement t) && t.ValueKind == JsonValueKind.Number ? t.GetDouble() : null;
                globalLimit = doc.RootElement.TryGetProperty("contextLimit", out JsonElement l) && l.ValueKind == JsonValueKind.Number ? l.GetInt32() : null;
            }
            catch (JsonException) { }
        }

        string? projectProvider = null;
        string? projectModel = null;
        string? projectAlias = null;
        double? projectTemp = null;
        int? projectLimit = null;

        if (File.Exists(projectWorkspace))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(projectWorkspace));
                projectProvider = doc.RootElement.TryGetProperty("provider", out JsonElement p) ? p.GetString() : null;
                projectModel = doc.RootElement.TryGetProperty("providerModel", out JsonElement m) ? m.GetString() : null;
                projectAlias = doc.RootElement.TryGetProperty("modelAlias", out JsonElement a) ? a.GetString() : null;
                projectTemp = doc.RootElement.TryGetProperty("temperature", out JsonElement t) && t.ValueKind == JsonValueKind.Number ? t.GetDouble() : null;
                projectLimit = doc.RootElement.TryGetProperty("contextLimit", out JsonElement l) && l.ValueKind == JsonValueKind.Number ? l.GetInt32() : null;
            }
            catch (JsonException) { }
        }

        string activeProvider = projectProvider ?? globalProvider ?? "(none)";
        string activeModel = projectModel ?? globalModel ?? "(none)";
        string activeAlias = projectAlias ?? globalAlias ?? "(none)";
        string activeTemp;
        string activeLimit;

        if (projectTemp.HasValue)
            activeTemp = $"{projectTemp:F2}";
        else if (globalTemp.HasValue)
            activeTemp = $"{globalTemp:F2} (inherited)";
        else
            activeTemp = "(default)";

        if (projectLimit.HasValue)
            activeLimit = $"{projectLimit:N0}";
        else if (globalLimit.HasValue)
            activeLimit = $"{globalLimit:N0} (inherited)";
        else
            activeLimit = "(auto)";

        bool modelExplicit = projectModel is not null;

        IProvider? provider = ProviderRegistry.Get(activeProvider);
        string displayName = provider?.DisplayName ?? activeProvider;
        ProviderCapabilities? caps = provider?.Capabilities;

        Console.WriteLine();
        Console.WriteLine("Provider Configuration");
        Console.WriteLine("----------------------");
        Console.WriteLine($"Provider    : {displayName}");

        string modelLabel = modelExplicit ? "(explicitly set)" : "(inherited from global config)";
        Console.WriteLine($"Model       : {activeModel} {modelLabel}");
        Console.WriteLine($"Alias       : {activeAlias}");
        Console.WriteLine($"Temperature : {activeTemp}");
        Console.WriteLine($"Context     : {activeLimit} tokens");

        if (caps is not null)
        {
            Console.WriteLine();
            Console.WriteLine("Capabilities");
            Console.WriteLine("------------");
            Console.WriteLine($"Streaming          : {(caps.SupportsStreaming ? "yes" : "no")}");
            Console.WriteLine($"Function Calling   : {(caps.SupportsFunctionCalling ? "yes" : "no")}");
            Console.WriteLine($"Vision             : {(caps.SupportsVision ? "yes" : "no")}");
            Console.WriteLine($"Max Context Length : {caps.MaxContextLength?.ToString("N0") ?? "unknown"}");
        }

        return true;
    }
}
