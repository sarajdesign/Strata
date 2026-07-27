using Studio.Figma;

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

        if (!FigmaBridge.IsRunning && ProjectWorkspace.SelectedProjectDirectory is not null)
            FigmaBridge.GetActiveSessionId();

        return true;
    }
}
