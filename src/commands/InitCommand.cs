using System.Text.Json;

namespace Studio.Commands;

public sealed class InitCommand : Studio.ICommand
{
    public string Name => "init";

    public bool Execute(string[] args)
    {
        const string studioDirectory = ".studio";
        string studioFilePath = Path.Combine(studioDirectory, "studio.json");

        if (File.Exists(studioFilePath))
        {
            Console.WriteLine("A Studio project already exists in this directory.");
            return true;
        }

        Console.Write("Project Name > ");
        string? projectName = Console.ReadLine()?.Trim();

        if (string.IsNullOrWhiteSpace(projectName))
        {
            Console.WriteLine("Project name is required.");
            return true;
        }

        string? target = SelectTarget();

        if (target is null)
        {
            return true;
        }

        Directory.CreateDirectory(studioDirectory);
        string projectJson = JsonSerializer.Serialize(
            new { projectName, target },
            new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(studioFilePath, projectJson);

        Console.WriteLine("Studio project initialized.");
        return true;
    }

    private static string? SelectTarget()
    {
        while (true)
        {
            Console.WriteLine("Target");
            Console.WriteLine("1 React");
            Console.WriteLine("2 Framer");
            Console.WriteLine("3 Webflow");
            Console.Write("Target > ");

            switch (Console.ReadLine()?.Trim())
            {
                case "1":
                    return "React";
                case "2":
                    return "Framer";
                case "3":
                    return "Webflow";
                default:
                    Console.WriteLine("Invalid target. Enter 1, 2, or 3.");
                    break;
            }
        }
    }
}
