using System.Text.Json;

namespace Studio.Commands;

public sealed class StatusCommand : Studio.ICommand
{
    public string Name => "status";

    public bool Execute(string[] args)
    {
        Console.WriteLine("Studio Status");
        Console.WriteLine("-------------");

        string studioFilePath = Path.Combine(".studio", "studio.json");

        if (!File.Exists(studioFilePath))
        {
            Console.WriteLine("No Studio project initialized.");
            return true;
        }

        using JsonDocument projectDocument = JsonDocument.Parse(File.ReadAllText(studioFilePath));
        string? projectName = projectDocument.RootElement.GetProperty("projectName").GetString();
        string? target = projectDocument.RootElement.GetProperty("target").GetString();

        Console.WriteLine($"Project: {projectName}");
        Console.WriteLine($"Target: {target}");

        return true;
    }
}
