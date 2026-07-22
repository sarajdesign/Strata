namespace Studio.Commands;

public sealed class SelectCommand : Studio.ICommand
{
    public string Name => "select";

    public bool Execute(string[] args)
    {
        if (args.Length == 1 && args[0] == ".")
        {
            ProjectWorkspace.SelectRootDirectory();
            return true;
        }

        ProjectWorkspace.PromptForProject();
        return true;
    }
}
