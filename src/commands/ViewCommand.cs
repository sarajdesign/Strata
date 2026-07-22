namespace Studio.Commands;

public sealed class ViewCommand : Studio.ICommand
{
    public string Name => "view";

    public bool Execute(string[] args)
    {
        Console.WriteLine("View is not implemented yet.");
        return true;
    }
}