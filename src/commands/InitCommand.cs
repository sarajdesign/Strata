using System.Text.Json;
using Studio.Figma;

namespace Studio.Commands;

public sealed class InitCommand : Studio.ICommand
{
    public string Name => "init";

    public bool Execute(string[] args)
    {
        Console.WriteLine("Press Esc to abort.");
        Console.Write("Project Name > ");
        string? projectName = ConsoleInput.ReadLineOrAbort()?.Trim();

        if (projectName is null)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(projectName))
        {
            Console.WriteLine("Project name is required.");
            return true;
        }

        string projectDirectory = Path.Combine(ProjectWorkspace.WorkspacesDirectory, projectName);

        if (Directory.Exists(projectDirectory))
        {
            Console.WriteLine("A folder with this project name already exists.");
            return true;
        }

        string? target = SelectTarget();

        if (target is null)
        {
            return true;
        }

        string studioDirectory = Path.Combine(projectDirectory, ".studio");
        string studioFilePath = Path.Combine(studioDirectory, "studio.json");

        Directory.CreateDirectory(studioDirectory);
        string projectJson = JsonSerializer.Serialize(
            new { projectName, target },
            new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(studioFilePath, projectJson);
        ProjectWorkspace.SelectProject(projectDirectory, projectName);

        if (!Figma.FigmaBridge.IsRunning)
            Figma.FigmaBridge.GetActiveSessionId();

        if (target.Equals("React", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Scaffolding Vite + React + TypeScript base template...");
            ScaffoldCommand.ScaffoldVite(projectDirectory, "react-ts");
        }

        Console.WriteLine("Studio project initialized.");
        return true;
    }

    private static string? SelectTarget()
    {
        Console.WriteLine("Target");
        Console.WriteLine("Enter a number, type to search, or press Enter for default.");
        var targets = new List<string> { "React", "Framer", "Webflow" };
        return ConsoleInput.SelectFromList(targets, "React", "Target > ");
    }
}
