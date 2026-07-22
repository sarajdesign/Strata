using System.Text.Json;

namespace Studio;

public sealed record ProjectInfo(string Name, string Target, string DirectoryPath);

public static class ProjectWorkspace
{
    public static string RootDirectory { get; } = Directory.GetCurrentDirectory();

    private static string WorkspaceFilePath => Path.Combine(RootDirectory, ".studio", "workspace.json");

    public static string? SelectedProjectDirectory { get; private set; }

    public static string? SelectedProjectName { get; private set; }

    public static IReadOnlyList<ProjectInfo> GetProjects()
    {
        List<ProjectInfo> projects = [];

        foreach (string directory in Directory.GetDirectories(RootDirectory))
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
        if (!File.Exists(WorkspaceFilePath))
        {
            return;
        }

        try
        {
            using JsonDocument workspaceDocument = JsonDocument.Parse(File.ReadAllText(WorkspaceFilePath));
            string? selectedProject = workspaceDocument.RootElement
                .TryGetProperty("selectedProject", out JsonElement selection)
                ? selection.GetString()
                : null;

            if (!string.IsNullOrWhiteSpace(selectedProject)
                && TryGetProject(selectedProject, out ProjectInfo? project))
            {
                SetSelectedProject(project!);
                return;
            }
        }
        catch (JsonException)
        {
        }

        SelectRootDirectory();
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

        for (int index = 0; index < projects.Count; index++)
        {
            Console.WriteLine($"{index} {projects[index].Name}");
        }

        Console.WriteLine("Press Esc to abort.");
        Console.Write("Project > ");

        string? input = ConsoleInput.ReadLineOrAbort();

        if (input is null)
        {
            return false;
        }

        if (!int.TryParse(input.Trim(), out int selection)
            || selection < 0
            || selection >= projects.Count)
        {
            Console.WriteLine("No project selected. Specify a project name or use \"select\" first.");
            return false;
        }

        SelectProject(projects[selection]);
        return true;
    }

    public static void SelectProject(ProjectInfo project)
    {
        SetSelectedProject(project);
        SaveSelection(project.Name);
    }

    public static void SelectProject(string projectDirectory, string projectName)
    {
        SetSelectedProject(new ProjectInfo(projectName, string.Empty, projectDirectory));
        SaveSelection(projectName);
    }

    public static void SelectRootDirectory()
    {
        SelectedProjectDirectory = null;
        SelectedProjectName = null;
        Directory.SetCurrentDirectory(RootDirectory);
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
        string workspaceDirectory = Path.GetDirectoryName(WorkspaceFilePath)!;
        Directory.CreateDirectory(workspaceDirectory);

        string workspaceJson = JsonSerializer.Serialize(
            new { selectedProject },
            new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(WorkspaceFilePath, workspaceJson);
    }
}
