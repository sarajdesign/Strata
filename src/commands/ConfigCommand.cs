using System.Text.Json;

namespace Studio.Commands;

public sealed class ConfigCommand : Studio.ICommand
{
    public string Name => "config";

    public bool Execute(string[] args)
    {
        if (ProjectWorkspace.SelectedProjectDirectory is null)
        {
            Console.WriteLine("No project selected.");
            Console.WriteLine("Run \"select\" first.");
            return true;
        }

        string studioFilePath = Path.Combine(ProjectWorkspace.SelectedProjectDirectory, ".studio", "studio.json");

        using JsonDocument projectDocument = JsonDocument.Parse(File.ReadAllText(studioFilePath));
        string? projectName = projectDocument.RootElement.GetProperty("projectName").GetString();
        string? target = projectDocument.RootElement.GetProperty("target").GetString();

        if (args.Length == 1 && args[0].Equals("target", StringComparison.OrdinalIgnoreCase))
        {
            UpdateTarget(studioFilePath, projectName, target);
            return true;
        }

        if (args.Length == 1 && args[0].Equals("name", StringComparison.OrdinalIgnoreCase))
        {
            UpdateName(studioFilePath, projectName, target);
            return true;
        }

        Console.WriteLine("Project Configuration");
        Console.WriteLine("---------------------");
        Console.WriteLine($"Name   : {projectName}");
        Console.WriteLine($"Target : {target}");

        return true;
    }

    private static void UpdateTarget(string studioFilePath, string? projectName, string? currentTarget)
    {
        Console.WriteLine("Press Esc to abort.");
        Console.WriteLine($"Current Target : {currentTarget}");
        Console.WriteLine();
        Console.WriteLine("0 React");
        Console.WriteLine("1 Framer");
        Console.WriteLine("2 Webflow");
        Console.Write("Target > ");

        string? input = ConsoleInput.ReadLineOrAbort();

        if (input is null)
        {
            return;
        }

        string? target = input.Trim() switch
        {
            "0" => "React",
            "1" => "Framer",
            "2" => "Webflow",
            _ => null
        };

        if (target is null)
        {
            Console.WriteLine("Invalid target. Enter 0, 1, or 2.");
            return;
        }

        string projectJson = JsonSerializer.Serialize(
            new { projectName, target },
            new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(studioFilePath, projectJson);
        Console.WriteLine("Configuration updated.");
    }

    private static void UpdateName(string studioFilePath, string? currentName, string? target)
    {
        Console.WriteLine("Press Esc to abort.");
        Console.WriteLine($"Current Name : {currentName}");
        Console.WriteLine();
        Console.Write("Project Name > ");

        string? projectName = ConsoleInput.ReadLineOrAbort()?.Trim();

        if (projectName is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(projectName))
        {
            Console.WriteLine("Project name is required.");
            return;
        }

        string projectDirectory = ProjectWorkspace.SelectedProjectDirectory!;
        DirectoryInfo? parentDirectory = Directory.GetParent(projectDirectory);

        if (parentDirectory is null)
        {
            Console.WriteLine("Project directory cannot be renamed.");
            return;
        }

        string renamedProjectDirectory = Path.Combine(parentDirectory.FullName, projectName);

        if (!projectDirectory.Equals(renamedProjectDirectory, StringComparison.OrdinalIgnoreCase)
            && Directory.Exists(renamedProjectDirectory))
        {
            Console.WriteLine("A folder with this project name already exists.");
            return;
        }

        string projectJson = JsonSerializer.Serialize(
            new { projectName, target },
            new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(studioFilePath, projectJson);

        if (!projectDirectory.Equals(renamedProjectDirectory, StringComparison.OrdinalIgnoreCase))
        {
            Directory.SetCurrentDirectory(parentDirectory.FullName);
            Directory.Move(projectDirectory, renamedProjectDirectory);
        }

        ProjectWorkspace.SelectProject(renamedProjectDirectory, projectName);

        Console.WriteLine("Configuration updated.");
    }
}
