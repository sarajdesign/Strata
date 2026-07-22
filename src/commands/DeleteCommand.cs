namespace Studio.Commands;

public sealed class DeleteCommand : Studio.ICommand
{
    public string Name => "delete";

    public bool Execute(string[] args)
    {
        if (!ProjectWorkspace.PromptForProject()
            || ProjectWorkspace.SelectedProjectName is null
            || !ProjectWorkspace.TryGetProject(ProjectWorkspace.SelectedProjectName, out ProjectInfo? project))
        {
            return true;
        }

        Console.WriteLine("Press Esc to abort.");
        Console.Write($"Delete project '{project!.Name}'? (y/N) > ");
        string? answer = ConsoleInput.ReadLineOrAbort()?.Trim();

        if (answer is null)
        {
            return true;
        }

        if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Deletion cancelled.");
            return true;
        }

        Console.Write($"Type \"{project.Name}\" to confirm > ");
        string? confirmation = ConsoleInput.ReadLineOrAbort();

        if (confirmation is null)
        {
            return true;
        }

        if (!string.Equals(confirmation, project.Name, StringComparison.Ordinal))
        {
            Console.WriteLine("Deletion cancelled.");
            return true;
        }

        ProjectWorkspace.SelectRootDirectory();
        Directory.Delete(project.DirectoryPath, recursive: true);

        Console.WriteLine("Project deleted.");
        return true;
    }
}
