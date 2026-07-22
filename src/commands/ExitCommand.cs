namespace Studio.Commands;

public sealed class ExitCommand : Studio.ICommand
{
    public string Name => "exit";

    public bool Execute(string[] args)
    {
        return false;
    }
}