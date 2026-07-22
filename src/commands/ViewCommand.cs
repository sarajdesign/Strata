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

        string studioFilePath = Path.Combine(project!.DirectoryPath, ".studio", "studio.json");

        Console.WriteLine("Studio Project");
        Console.WriteLine("--------------");
        Console.WriteLine($"Name      : {project.Name}");
        Console.WriteLine($"Target    : {project.Target}");
        Console.WriteLine($"Directory : {project.DirectoryPath}");
        Console.WriteLine($"Config    : {Path.Combine(".studio", "studio.json")}");

        return true;
    }
}
