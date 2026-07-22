using System.Text.Json;

namespace Studio;

public sealed record ProjectInfo(string Name, string Target, string DirectoryPath);

public static class ProjectWorkspace
{
    public static string RootDirectory { get; } = Directory.GetCurrentDirectory();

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
        SelectProject(project.DirectoryPath, project.Name);
    }

    public static void SelectProject(string projectDirectory, string projectName)
    {
        SelectedProjectDirectory = projectDirectory;
        SelectedProjectName = projectName;
        Directory.SetCurrentDirectory(projectDirectory);
    }

    public static void SelectRootDirectory()
    {
        SelectedProjectDirectory = null;
        SelectedProjectName = null;
        Directory.SetCurrentDirectory(RootDirectory);
    }
}
