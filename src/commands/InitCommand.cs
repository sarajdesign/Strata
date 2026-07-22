using System.Text.Json;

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

        string projectDirectory = Path.Combine(ProjectWorkspace.RootDirectory, projectName);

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

        Console.WriteLine("Studio project initialized.");
        return true;
    }

    private static string? SelectTarget()
    {
        while (true)
        {
            Console.WriteLine("Target");
            Console.WriteLine("0 React");
            Console.WriteLine("1 Framer");
            Console.WriteLine("2 Webflow");
            Console.Write("Target > ");

            string? input = ConsoleInput.ReadLineOrAbort();

            if (input is null)
            {
                return null;
            }

            switch (input.Trim())
            {
                case "0":
                    return "React";
                case "1":
                    return "Framer";
                case "2":
                    return "Webflow";
                default:
                    Console.WriteLine("Invalid target. Enter 0, 1, or 2.");
                    break;
            }
        }
    }
}
