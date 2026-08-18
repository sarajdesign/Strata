using System.Text.Json;
using System.Text.Json.Serialization;

namespace Studio;

public sealed record ProjectInfo(string Name, string Target, string DirectoryPath);

public static class ProjectWorkspace
{
    public static string RootDirectory { get; } = Directory.GetCurrentDirectory();

    public static string WorkspacesDirectory { get; } =
        Path.Combine(RootDirectory, "workspaces");

    private static string RootWorkspaceFilePath => Path.Combine(RootDirectory, ".studio", "workspace.json");

    private static string ActiveWorkspaceFilePath => SelectedProjectDirectory is not null
        ? Path.Combine(SelectedProjectDirectory, ".studio", "workspace.json")
        : RootWorkspaceFilePath;

    public static string? SelectedProjectDirectory { get; private set; }

    public static string? SelectedProjectName { get; private set; }

    public static string? SelectedProvider { get; set; }

    public static string? SelectedProviderModel { get; set; }

    public static string? SelectedProviderEndpoint { get; set; }

    public static string? SelectedModelListEndpoint { get; set; }

    public static string? SelectedCustomProviderName { get; set; }

    public static string? SelectedModelAlias { get; set; }

    public static double? SelectedTemperature { get; set; }

    public static int? SelectedContextLimit { get; set; }

    public static string? SelectedPromptTier { get; set; }

    public static string? SelectedVisionProvider { get; set; }
    public static string? SelectedVisionModel { get; set; }
    public static string? SelectedVisionEndpoint { get; set; }

    public static IReadOnlyList<ProjectInfo> GetProjects()
    {
        List<ProjectInfo> projects = [];

        foreach (string root in new[] { RootDirectory, WorkspacesDirectory })
        {
            if (!Directory.Exists(root)) continue;

            foreach (string directory in Directory.GetDirectories(root))
            {
                string studioFilePath = Path.Combine(directory, ".studio", "studio.json");

                if (!File.Exists(studioFilePath))
                {
                    continue;
                }

                using JsonDocument projectDocument = JsonDocument.Parse(File.ReadAllText(studioFilePath));
                string? projectName = projectDocument.RootElement.GetProperty("projectName").GetString();
                string? target = projectDocument.RootElement.GetProperty("target").GetString();

                if (!string.IsNullOrWhiteSpace(projectName) && !string.IsNullOrWhiteSpace(target))
                {
                    projects.Add(new ProjectInfo(projectName, target, directory));
                }
            }
        }

        return projects;
    }

    public static bool TryGetProject(string projectName, out ProjectInfo? project)
    {
        project = GetProjects().FirstOrDefault(item =>
            item.Name.Equals(projectName, StringComparison.OrdinalIgnoreCase));

        return project is not null;
    }

    public static void RestoreSelection()
    {
        if (!File.Exists(RootWorkspaceFilePath))
        {
            return;
        }

        try
        {
            using JsonDocument rootDoc = JsonDocument.Parse(File.ReadAllText(RootWorkspaceFilePath));

            // Load root-level provider defaults
            SelectedProvider = rootDoc.RootElement
                .TryGetProperty("provider", out JsonElement p) ? p.GetString() : null;
            SelectedProviderModel = rootDoc.RootElement
                .TryGetProperty("providerModel", out JsonElement m) ? m.GetString() : null;
            SelectedProviderEndpoint = rootDoc.RootElement
                .TryGetProperty("providerEndpoint", out JsonElement e) ? e.GetString() : null;
            SelectedModelListEndpoint = rootDoc.RootElement
                .TryGetProperty("modelListEndpoint", out JsonElement mle) ? mle.GetString() : null;
            SelectedCustomProviderName = rootDoc.RootElement
                .TryGetProperty("customProviderName", out JsonElement c) ? c.GetString() : null;
            SelectedModelAlias = rootDoc.RootElement
                .TryGetProperty("modelAlias", out JsonElement a) ? a.GetString() : null;
            SelectedTemperature = rootDoc.RootElement
                .TryGetProperty("temperature", out JsonElement t) && t.ValueKind == JsonValueKind.Number ? t.GetDouble() : null;
            SelectedContextLimit = rootDoc.RootElement
                .TryGetProperty("contextLimit", out JsonElement l) && l.ValueKind == JsonValueKind.Number ? l.GetInt32() : null;
            SelectedPromptTier = rootDoc.RootElement
                .TryGetProperty("promptTier", out JsonElement pt) ? pt.GetString() : null;
            SelectedVisionProvider = rootDoc.RootElement
                .TryGetProperty("visionProvider", out JsonElement vp) ? vp.GetString() : null;
            SelectedVisionModel = rootDoc.RootElement
                .TryGetProperty("visionModel", out JsonElement vm) ? vm.GetString() : null;
            SelectedVisionEndpoint = rootDoc.RootElement
                .TryGetProperty("visionEndpoint", out JsonElement ve) ? ve.GetString() : null;

            // Read selected project
            string? selectedProject = rootDoc.RootElement
                .TryGetProperty("selectedProject", out JsonElement s) ? s.GetString() : null;

            if (!string.IsNullOrWhiteSpace(selectedProject)
                && TryGetProject(selectedProject, out ProjectInfo? project))
            {
                SetSelectedProject(project!);
                LoadScopeSettings();
                return;
            }
        }
        catch (JsonException)
        {
        }

        SelectRootDirectory();
    }

    private static void LoadScopeSettings()
    {
        if (!File.Exists(ActiveWorkspaceFilePath))
            return;

        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(ActiveWorkspaceFilePath));

            if (doc.RootElement.TryGetProperty("provider", out JsonElement p))
                SelectedProvider = p.GetString();
            if (doc.RootElement.TryGetProperty("providerModel", out JsonElement m))
                SelectedProviderModel = m.GetString();
            if (doc.RootElement.TryGetProperty("providerEndpoint", out JsonElement e))
                SelectedProviderEndpoint = e.GetString();
            if (doc.RootElement.TryGetProperty("modelListEndpoint", out JsonElement mle))
                SelectedModelListEndpoint = mle.GetString();
            if (doc.RootElement.TryGetProperty("customProviderName", out JsonElement c))
                SelectedCustomProviderName = c.GetString();
            if (doc.RootElement.TryGetProperty("modelAlias", out JsonElement a))
                SelectedModelAlias = a.GetString();
            if (doc.RootElement.TryGetProperty("temperature", out JsonElement t) && t.ValueKind == JsonValueKind.Number)
                SelectedTemperature = t.GetDouble();
            if (doc.RootElement.TryGetProperty("contextLimit", out JsonElement l) && l.ValueKind == JsonValueKind.Number)
                SelectedContextLimit = l.GetInt32();
            if (doc.RootElement.TryGetProperty("promptTier", out JsonElement pt))
                SelectedPromptTier = pt.GetString();
            if (doc.RootElement.TryGetProperty("visionProvider", out JsonElement vp))
                SelectedVisionProvider = vp.GetString();
            if (doc.RootElement.TryGetProperty("visionModel", out JsonElement vm))
                SelectedVisionModel = vm.GetString();
            if (doc.RootElement.TryGetProperty("visionEndpoint", out JsonElement ve))
                SelectedVisionEndpoint = ve.GetString();
        }
        catch (JsonException)
        {
        }
    }

    public static bool PromptForProject()
    {
        IReadOnlyList<ProjectInfo> projects = GetProjects();

        if (projects.Count == 0)
        {
            Console.WriteLine("No Studio projects found.");
            Console.WriteLine("Run \"init\" first.");
            return false;
        }

        Console.WriteLine("Available Studio Projects");
        Console.WriteLine("-------------------------");
        Console.WriteLine("Enter a number, type to search, or press Enter for default.");

        var projectNames = projects.Select(p => p.Name).ToList();
        string? picked = ConsoleInput.SelectFromList(projectNames, prompt: "Project > ");
        if (picked is null) return false;

        var project = projects.First(p => p.Name.Equals(picked, StringComparison.OrdinalIgnoreCase));
        SelectProject(project);
        return true;
    }

    public static void SelectProject(ProjectInfo project)
    {
        SetSelectedProject(project);
        SaveSelection(project.Name);
        LoadScopeSettings();
    }

    public static void SelectProject(string projectDirectory, string projectName)
    {
        SetSelectedProject(new ProjectInfo(projectName, string.Empty, projectDirectory));
        SaveSelection(projectName);
        SaveWorkspace();
    }

    public static void SaveWorkspace()
    {
        string workspaceDirectory = Path.GetDirectoryName(ActiveWorkspaceFilePath)!;
        Directory.CreateDirectory(workspaceDirectory);

        string workspaceJson = JsonSerializer.Serialize(
            new
            {
                provider = SelectedProvider,
                providerModel = SelectedProviderModel,
                providerEndpoint = SelectedProviderEndpoint,
                modelListEndpoint = SelectedModelListEndpoint,
                customProviderName = SelectedCustomProviderName,
                modelAlias = SelectedModelAlias,
                temperature = SelectedTemperature,
                contextLimit = SelectedContextLimit,
                promptTier = SelectedPromptTier,
                visionProvider = SelectedVisionProvider,
                visionModel = SelectedVisionModel,
                visionEndpoint = SelectedVisionEndpoint
            },
            new JsonSerializerOptions { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });

        File.WriteAllText(ActiveWorkspaceFilePath, workspaceJson);
    }

    public static void SelectRootDirectory()
    {
        SelectedProjectDirectory = null;
        SelectedProjectName = null;
        Directory.SetCurrentDirectory(RootDirectory);

        // Reload root-level provider defaults
        if (File.Exists(RootWorkspaceFilePath))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(RootWorkspaceFilePath));
                SelectedProvider = doc.RootElement
                    .TryGetProperty("provider", out JsonElement p) ? p.GetString() : null;
                SelectedProviderModel = doc.RootElement
                    .TryGetProperty("providerModel", out JsonElement m) ? m.GetString() : null;
                SelectedProviderEndpoint = doc.RootElement
                    .TryGetProperty("providerEndpoint", out JsonElement e) ? e.GetString() : null;
                SelectedModelListEndpoint = doc.RootElement
                    .TryGetProperty("modelListEndpoint", out JsonElement mle) ? mle.GetString() : null;
                SelectedCustomProviderName = doc.RootElement
                    .TryGetProperty("customProviderName", out JsonElement c) ? c.GetString() : null;
                SelectedModelAlias = doc.RootElement
                    .TryGetProperty("modelAlias", out JsonElement a) ? a.GetString() : null;
                SelectedTemperature = doc.RootElement
                    .TryGetProperty("temperature", out JsonElement t) && t.ValueKind == JsonValueKind.Number ? t.GetDouble() : null;
                SelectedContextLimit = doc.RootElement
                    .TryGetProperty("contextLimit", out JsonElement l) && l.ValueKind == JsonValueKind.Number ? l.GetInt32() : null;
                SelectedPromptTier = doc.RootElement
                    .TryGetProperty("promptTier", out JsonElement pt) ? pt.GetString() : null;
                SelectedVisionProvider = doc.RootElement
                    .TryGetProperty("visionProvider", out JsonElement vp) ? vp.GetString() : null;
                SelectedVisionModel = doc.RootElement
                    .TryGetProperty("visionModel", out JsonElement vm) ? vm.GetString() : null;
                SelectedVisionEndpoint = doc.RootElement
                    .TryGetProperty("visionEndpoint", out JsonElement ve) ? ve.GetString() : null;
            }
            catch (JsonException) { }
        }

        SaveSelection(null);
    }

    private static void SetSelectedProject(ProjectInfo project)
    {
        SelectedProjectDirectory = project.DirectoryPath;
        SelectedProjectName = project.Name;
        Directory.SetCurrentDirectory(project.DirectoryPath);
    }

    private static void SaveSelection(string? selectedProject)
    {
        string workspaceDirectory = Path.GetDirectoryName(RootWorkspaceFilePath)!;
        Directory.CreateDirectory(workspaceDirectory);

        // Preserve existing root provider defaults
        string? existingProvider = null;
        string? existingModel = null;
        string? existingEndpoint = null;
        string? existingModelListEndpoint = null;
        string? existingCustomName = null;
        string? existingAlias = null;
        double? existingTemperature = null;
        int? existingContextLimit = null;
        string? existingPromptTier = null;
        string? existingVisionProvider = null;
        string? existingVisionModel = null;
        string? existingVisionEndpoint = null;

        if (File.Exists(RootWorkspaceFilePath))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(RootWorkspaceFilePath));
                existingProvider = doc.RootElement.TryGetProperty("provider", out JsonElement p)
                    ? p.GetString() : null;
                existingModel = doc.RootElement.TryGetProperty("providerModel", out JsonElement m)
                    ? m.GetString() : null;
                existingEndpoint = doc.RootElement.TryGetProperty("providerEndpoint", out JsonElement e)
                    ? e.GetString() : null;
                existingModelListEndpoint = doc.RootElement.TryGetProperty("modelListEndpoint", out JsonElement mle)
                    ? mle.GetString() : null;
                existingCustomName = doc.RootElement.TryGetProperty("customProviderName", out JsonElement c)
                    ? c.GetString() : null;
                existingAlias = doc.RootElement.TryGetProperty("modelAlias", out JsonElement a)
                    ? a.GetString() : null;
                existingTemperature = doc.RootElement.TryGetProperty("temperature", out JsonElement t) && t.ValueKind == JsonValueKind.Number
                    ? t.GetDouble() : null;
                existingContextLimit = doc.RootElement.TryGetProperty("contextLimit", out JsonElement l) && l.ValueKind == JsonValueKind.Number
                    ? l.GetInt32() : null;
                existingPromptTier = doc.RootElement.TryGetProperty("promptTier", out JsonElement pt)
                    ? pt.GetString() : null;
                existingVisionProvider = doc.RootElement.TryGetProperty("visionProvider", out JsonElement vp)
                    ? vp.GetString() : null;
                existingVisionModel = doc.RootElement.TryGetProperty("visionModel", out JsonElement vm)
                    ? vm.GetString() : null;
                existingVisionEndpoint = doc.RootElement.TryGetProperty("visionEndpoint", out JsonElement ve)
                    ? ve.GetString() : null;
            }
            catch (JsonException) { }
        }

        string workspaceJson = JsonSerializer.Serialize(
            new
            {
                selectedProject,
                provider = existingProvider ?? SelectedProvider,
                providerModel = existingModel ?? SelectedProviderModel,
                providerEndpoint = existingEndpoint ?? SelectedProviderEndpoint,
                modelListEndpoint = existingModelListEndpoint ?? SelectedModelListEndpoint,
                customProviderName = existingCustomName ?? SelectedCustomProviderName,
                modelAlias = existingAlias ?? SelectedModelAlias,
                temperature = existingTemperature ?? SelectedTemperature,
                contextLimit = existingContextLimit ?? SelectedContextLimit,
                promptTier = existingPromptTier ?? SelectedPromptTier,
                visionProvider = existingVisionProvider ?? SelectedVisionProvider,
                visionModel = existingVisionModel ?? SelectedVisionModel,
                visionEndpoint = existingVisionEndpoint ?? SelectedVisionEndpoint
            },
            new JsonSerializerOptions { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });

        File.WriteAllText(RootWorkspaceFilePath, workspaceJson);
    }
}
